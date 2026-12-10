using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using DAL.Models.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

/// <summary>
/// Late-return escalation: notice → fixed fine (from platform settings) → freeze.
/// Fines exceeding the booking deposit become a Debt with a deadline.
/// Called hourly by LateReturnJob.
/// </summary>
public class PenaltyService : IPenaltyService
{
    private readonly AppDbContext _db;
    public PenaltyService(AppDbContext db) => _db = db;

    public async Task ProcessLateReturnsAsync()
    {
        var settings = await _db.PlatformSettings.FirstOrDefaultAsync();
        var debtDays = settings?.DebtDeadlineDays ?? 14;
        var fineDay1 = settings?.LateFineDay1Amount ?? 50m;
        var fineDay2 = settings?.LateFineDay2Amount ?? 100m;
        var fineWeek = settings?.LateFineWeekAmount ?? 300m;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var overdue = await _db.Bookings
            .Include(b => b.Tool)
            .Where(b => b.Status == BookingStatusEnum.Active && b.ReturnDate < today)
            .ToListAsync();

        foreach (var b in overdue)
        {
            var daysLate = Math.Max(1, today.DayNumber - b.ReturnDate.DayNumber);
            var now = DateTime.UtcNow;

            var existing = await _db.LateReturns
                .Where(l => l.BookingId == b.BookingId)
                .OrderByDescending(l => l.LateReturnId).FirstOrDefaultAsync();

            // fixed fine ladder: 1 day / 2 days / 1 week — amounts from settings
            var penalty = daysLate >= 7 ? fineWeek : daysLate >= 2 ? fineDay2 : fineDay1;

            if (existing is null)
            {
                _db.LateReturns.Add(new LateReturn
                {
                    BookingId = b.BookingId, ToolId = b.ToolId, BorrowerUserId = b.BorrowerUserId,
                    DueDate = b.ReturnDate, DelayDays = daysLate, GraceHoursUsed = 0,
                    PenaltyAmount = penalty, Status = LateReturnStatusEnum.Warning, WarningSent = true,
                    WarningSentAt = now, CreatedAt = now,
                });
                Notify(b.BorrowerUserId, "LateReturn", "Late return warning",
                    $"Booking #{b.BookingId} ({b.Tool?.Name}) is {daysLate} day(s) overdue. A fine of {penalty:0.00} EGP applies on {b.ReturnDate.AddDays(1):yyyy-MM-dd}.", now);
                continue;
            }

            // escalate warning → fine once the borrower is 2+ days late
            if (existing.Status == LateReturnStatusEnum.Warning && daysLate >= 2)
            {
                // mark fine applied and charge
                existing.Status = LateReturnStatusEnum.FineApplied;
                existing.DelayDays = daysLate;
                existing.PenaltyAmount = penalty;
                await ChargeFineAsync(b, penalty, daysLate, now);
            }
            else if (existing.Status == LateReturnStatusEnum.FineApplied && daysLate >= 7 && !existing.AccountFrozen)
            {
                existing.Status = LateReturnStatusEnum.AccountFrozen;
                existing.AccountFrozen = true;
                existing.FrozenAt = now;
                var borrower = await _db.Users.FindAsync(b.BorrowerUserId);
                if (borrower is not null) borrower.IsFrozen = true;
                Notify(b.BorrowerUserId, "LateReturn", "Account frozen",
                    $"Your account was frozen — booking #{b.BookingId} is {daysLate} days overdue.", now);
                Notify(b.LenderUserId, "LateReturn", "Borrower account frozen",
                    $"The borrower on booking #{b.BookingId} was frozen for a {daysLate}-day late return.", now);
            }

            await _db.SaveChangesAsync();
        }
    }

    /// <summary>Charge the fixed fine: deposit covers first, overflow becomes a Debt.</summary>
    private async Task ChargeFineAsync(Booking b, decimal penalty, int daysLate, DateTime now)
    {
        var borrower = await _db.Users.FindAsync(b.BorrowerUserId);
        if (borrower is null) return;

        var depositHeld = b.DepositAmount;
        var fromDeposit = Math.Min(penalty, depositHeld);
        var remainder = penalty - fromDeposit;

        // reduce held deposit record if covered
        if (fromDeposit > 0)
        {
            var dep = await _db.Deposits.FirstOrDefaultAsync(d => d.BookingId == b.BookingId);
            if (dep is not null)
            {
                dep.Amount = Math.Max(0, dep.Amount - fromDeposit);
                if (dep.Amount == 0) dep.Status = DepositStatusEnum.Forfeited;
            }
            b.DepositAmount = Math.Max(0, b.DepositAmount - fromDeposit);
        }

        // remainder: try wallet, else Debt
        if (remainder > 0)
        {
            if (borrower.WalletBalance >= remainder)
            {
                borrower.WalletBalance -= remainder;
                _db.Transactions.Add(new Transaction
                {
                    UserId = borrower.UserId, BookingId = b.BookingId, Type = TransactionTypeEnum.Fine,
                    Amount = -remainder, BalanceAfter = borrower.WalletBalance, Status = TransactionStatusEnum.Completed,
                    Description = $"Late return fine (wallet) — booking #{b.BookingId} ({daysLate} days)",
                    Reference = $"LR-{b.BookingId}", CreatedAt = now,
                });
            }
            else
            {
                var debtDays = (await _db.PlatformSettings.FirstOrDefaultAsync())?.DebtDeadlineDays ?? 14;
                _db.Debts.Add(new Debt
                {
                    UserId = borrower.UserId, BookingId = b.BookingId, Amount = remainder,
                    Reason = DebtReasonEnum.Fine, Status = DebtStatusEnum.Active,
                    CreatedAt = now, DeadlineAt = now.AddDays(debtDays),
                });
                borrower.DebtBalance += remainder;
                Notify(borrower.UserId, "Debt", "Fine converted to debt",
                    $"{remainder:0.00} EGP of the late fine for booking #{b.BookingId} became a debt — pay within {debtDays} days.", now);
            }
        }

        _db.Transactions.Add(new Transaction
        {
            UserId = borrower.UserId, BookingId = b.BookingId, Type = TransactionTypeEnum.Fine,
            Amount = -penalty, BalanceAfter = borrower.WalletBalance, Status = TransactionStatusEnum.Completed,
            Description = $"Late return fine — booking #{b.BookingId} ({daysLate} days)",
            Reference = $"LRF-{b.BookingId}", CreatedAt = now,
        });
        Notify(b.BorrowerUserId, "LateReturn", "Late return fine applied",
            $"A fine of {penalty:0.00} EGP was applied for booking #{b.BookingId} ({daysLate} day(s) late).", now);
    }

    private void Notify(int userId, string type, string title, string msg, DateTime now)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId, Type = type, Title = title, Message = msg,
            Priority = NotificationPriorityEnum.High, CreatedAt = now,
        });
    }
}
