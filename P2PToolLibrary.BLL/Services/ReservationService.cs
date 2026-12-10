using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using DAL.Models.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class ReservationService : IReservationService
{
    private static readonly BookingStatusEnum[] BlockingStatuses =
    {
        BookingStatusEnum.Approved, BookingStatusEnum.Paid, BookingStatusEnum.Active,
        BookingStatusEnum.Returned, BookingStatusEnum.Disputed
    };

    private readonly AppDbContext _db;
    private readonly IDisputeService _disputes;
    public ReservationService(AppDbContext db, IDisputeService disputes)
    {
        _db = db;
        _disputes = disputes;
    }

    public async Task<BookingResult> CreateBookingAsync(int toolId, int borrowerId,
        DateTime pickupDate, DateTime returnDate, Func<int, string> bookingUrlFactory)
    {
        var tool = await _db.Tools.Include(t => t.OwnerUser)
            .FirstOrDefaultAsync(t => t.ToolId == toolId && t.IsActive && t.Status == ToolStatusEnum.Available);
        if (tool is null) return new BookingResult { Error = "NOT_FOUND" };

        var paused = await _db.PlatformSettings.Where(s => s.SettingsId == 1)
            .Select(s => s.PlatformPaused).FirstOrDefaultAsync();
        if (paused) return new BookingResult { Error = "PAUSED" };

        var borrower = await _db.Users.FindAsync(borrowerId);
        if (borrower is null) return new BookingResult { Error = "NOT_FOUND" };
        if (borrower.KycStatus != KycStatusEnum.Approved) return new BookingResult { Error = "KYC_REQUIRED" };
        if (borrower.IsFrozen) return new BookingResult { Error = "FROZEN" };
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var suspended = await _db.UserSuspensions.AnyAsync(s =>
            s.UserId == borrowerId && s.Status == SuspensionStatusEnum.Active &&
            (s.EndDate == null || s.EndDate >= today));
        if (suspended) return new BookingResult { Error = "SUSPENDED" };

        var from = DateOnly.FromDateTime(pickupDate);
        var to = DateOnly.FromDateTime(returnDate);
        var now = DateTime.UtcNow;

        if (borrowerId == tool.OwnerUserId) return new BookingResult { Error = "OWN_TOOL" };
        if (to <= from) return new BookingResult { Error = "BAD_DATES" };
        if (from <= DateOnly.FromDateTime(now)) return new BookingResult { Error = "START_IN_PAST" };
        if (to.DayNumber - from.DayNumber > tool.MaxBorrowDays)
            return new BookingResult { Error = $"MAX_DAYS:{tool.MaxBorrowDays}" };

        // owner-approved pending requests and paid/active bookings block the period — unapproved pending requests may coexist
        var hasConflict = await _db.Bookings.AnyAsync(b =>
            b.ToolId == toolId &&
            (BlockingStatuses.Contains(b.Status) || (b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt != null)) &&
            b.PickupDate < to && b.ReturnDate > from);
        if (hasConflict) return new BookingResult { Error = "CONFLICT" };

        var blocked = await _db.ToolAvailabilities.AnyAsync(a =>
            a.ToolId == toolId && a.Date >= from && a.Date < to && a.Status == AvailabilityStatusEnum.Unavailable);
        if (blocked) return new BookingResult { Error = "UNAVAILABLE" };

        var days = to.DayNumber - from.DayNumber;
        var rental = tool.PricePerDay * days;
        var insurance = Math.Round(rental * tool.InsurancePercentage / 100m, 2);

        var settings = await _db.PlatformSettings.FirstOrDefaultAsync();
        var commissionPct = settings?.PlatformCommissionPercentage ?? 18m;
        var platformFee = Math.Round(rental * commissionPct / 100m, 2);
        var depositPct = settings?.DefaultDepositPercentage ?? 30m;
        var deposit = Math.Round((tool.EstimatedValue ?? 0m) * depositPct / 100m, 2);

        var booking = new Booking
        {
            ToolId = toolId,
            BorrowerUserId = borrowerId,
            LenderUserId = tool.OwnerUserId,
            PickupDate = from,
            ReturnDate = to,
            RentalAmount = rental,
            InsuranceAmount = insurance,
            PlatformFee = platformFee,
            DepositAmount = deposit,
            DepositStatus = DepositStatusEnum.Pending,
            TotalAmount = rental + insurance + platformFee + deposit,
            WalletCreditApplied = 0,
            FinalAmountDue = rental + insurance + platformFee,
            Status = BookingStatusEnum.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync();

            var url = bookingUrlFactory(booking.BookingId);
            _db.Notifications.Add(new Notification
            {
                UserId = tool.OwnerUserId,
                Type = "Booking",
                Title = "New booking request",
                Message = $"A member wants to rent {tool.Name} ({from:yyyy-MM-dd} → {to:yyyy-MM-dd}). Approve or reject within the deadline.",
                Priority = NotificationPriorityEnum.Normal,
                ActionUrl = url,
                CreatedAt = now,
            });
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException)
        {
            await tx.RollbackAsync();
            _db.ChangeTracker.Clear();
            return new BookingResult { Error = "RACE" };
        }

        return new BookingResult { Success = true, Booking = booking };
    }

    public async Task<BookingResult> OwnerApproveAsync(int bookingId, int ownerUserId, Func<int, string> bookingUrlFactory)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };
        if (booking.LenderUserId != ownerUserId) return new BookingResult { Error = "FORBIDDEN" };
        if (booking.Status != BookingStatusEnum.Pending || booking.OwnerApprovedAt.HasValue)
            return new BookingResult { Error = "NOT_PENDING", Booking = booking };

        // the tool may have become unavailable since the request — re-check
        var stillBlocked = await _db.Bookings.AnyAsync(b =>
            b.BookingId != bookingId && b.ToolId == booking.ToolId &&
            (BlockingStatuses.Contains(b.Status) || (b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt != null)) &&
            b.PickupDate < booking.ReturnDate && b.ReturnDate > booking.PickupDate);
        if (stillBlocked) return new BookingResult { Error = "CONFLICT", Booking = booking };

        var now = DateTime.UtcNow;
        var settings = await _db.PlatformSettings.FirstOrDefaultAsync();
        var deadlineHours = settings?.PaymentDeadlineHours ?? 12;

        // Keep the booking Pending until payment succeeds. OwnerApprovedAt marks owner approval.
        booking.OwnerApprovedAt = now;
        booking.PaymentDeadlineAt = now.AddHours(deadlineHours);
        booking.UpdatedAt = now;

        // auto-reject other pending requests overlapping this period
        var overlapping = await _db.Bookings
            .Where(b => b.BookingId != bookingId && b.ToolId == booking.ToolId &&
                b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt == null &&
                b.PickupDate < booking.ReturnDate && b.ReturnDate > booking.PickupDate)
            .ToListAsync();
        foreach (var o in overlapping)
        {
            o.Status = BookingStatusEnum.Rejected;
            o.UpdatedAt = now;
            _db.Notifications.Add(new Notification
            {
                UserId = o.BorrowerUserId, Type = "Booking", Title = "Request auto-rejected",
                Message = $"Your request for {booking.Tool?.Name} ({o.PickupDate:yyyy-MM-dd} → {o.ReturnDate:yyyy-MM-dd}) was rejected — the owner approved another booking overlapping your dates.",
                Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
            });
        }

        var url = bookingUrlFactory(booking.BookingId);
        _db.Notifications.Add(new Notification
        {
            UserId = booking.BorrowerUserId, Type = "Booking", Title = "Booking approved — payment required",
            Message = $"The owner approved your request for {booking.Tool?.Name}. Complete payment within {deadlineHours} hours to confirm the booking.",
            Priority = NotificationPriorityEnum.High, ActionUrl = url, CreatedAt = now,
        });

        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    public async Task<BookingResult> OwnerRejectAsync(int bookingId, int ownerUserId, string? reason)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };
        if (booking.LenderUserId != ownerUserId) return new BookingResult { Error = "FORBIDDEN" };
        if (booking.Status != BookingStatusEnum.Pending || booking.OwnerApprovedAt.HasValue)
            return new BookingResult { Error = "NOT_PENDING", Booking = booking };

        var now = DateTime.UtcNow;
        booking.Status = BookingStatusEnum.Rejected;
        booking.CancellationReason = reason;
        booking.UpdatedAt = now;

        _db.Notifications.Add(new Notification
        {
            UserId = booking.BorrowerUserId, Type = "Booking", Title = "Booking rejected",
            Message = $"Your request for {booking.Tool?.Name} was rejected.{(string.IsNullOrEmpty(reason) ? "" : $" Reason: {reason}")}",
            Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
        });

        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    public async Task<BookingResult> PayBookingAsync(int bookingId, int userId, Func<int, string> bookingUrlFactory)
    {
        // Expire owner-approved, unpaid requests synchronously as well as through the background job.
        // Owner approval is tracked by OwnerApprovedAt while the booking remains Pending until payment.
        await ExpireUnpaidApprovedAsync();

        var booking = await _db.Bookings.Include(b => b.Tool).ThenInclude(t => t.Zone)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };
        if (booking.BorrowerUserId != userId) return new BookingResult { Error = "FORBIDDEN" };
        if (booking.Status == BookingStatusEnum.Expired && booking.PaymentDeadlineAt is { } expiredAt && DateTime.UtcNow >= expiredAt)
            return new BookingResult { Error = "PAYMENT_EXPIRED", Booking = booking };
        if (!((booking.Status == BookingStatusEnum.Pending && booking.OwnerApprovedAt.HasValue) ||
              (booking.Status == BookingStatusEnum.Approved && booking.PaidAt == null)))
            return new BookingResult { Error = "NOT_APPROVED", Booking = booking };
        if (booking.PaymentDeadlineAt is { } dl && DateTime.UtcNow >= dl)
        {
            await ExpireUnpaidApprovedAsync();
            return new BookingResult { Error = "PAYMENT_EXPIRED", Booking = booking };
        }

        // re-verify the period is still free before taking money
        var conflict = await _db.Bookings.AnyAsync(b =>
            b.BookingId != bookingId && b.ToolId == booking.ToolId &&
            (BlockingStatuses.Contains(b.Status) || (b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt != null)) &&
            b.PickupDate < booking.ReturnDate && b.ReturnDate > booking.PickupDate);
        if (conflict) return new BookingResult { Error = "CONFLICT", Booking = booking };

        var borrower = await _db.Users.FindAsync(booking.BorrowerUserId);
        var totalCharge = booking.FinalAmountDue + booking.DepositAmount;
        if (borrower is null || borrower.WalletBalance < totalCharge)
            return new BookingResult { Error = "INSUFFICIENT_FUNDS", Booking = booking };

        var now = DateTime.UtcNow;
        borrower.WalletBalance -= totalCharge;

        // rental + deposit go into escrow — the lender is paid only after verified return
        _db.Transactions.Add(new Transaction
        {
            UserId = borrower.UserId, BookingId = booking.BookingId,
            Type = TransactionTypeEnum.EscrowHold, Amount = -totalCharge, Status = TransactionStatusEnum.Held,
            Description = $"Escrow hold — rental + deposit for {booking.Tool?.Name} (booking #{booking.BookingId})",
            Reference = $"ESC-{booking.BookingId}", CreatedAt = now,
        });

        _db.Deposits.Add(new Deposit
        {
            BookingId = booking.BookingId, Amount = booking.DepositAmount,
            Status = DepositStatusEnum.Held, HeldAt = now,
        });

        booking.Status = BookingStatusEnum.Approved;
        booking.PaidAt = now;
        booking.DepositStatus = DepositStatusEnum.Held;
        booking.UpdatedAt = now;

        _db.Handovers.Add(new Handover
        {
            BookingId = booking.BookingId, ToolId = booking.ToolId,
            BorrowerUserId = booking.BorrowerUserId, LenderUserId = booking.LenderUserId,
            ScheduledAt = booking.PickupDate.ToDateTime(new TimeOnly(10, 0)),
            Location = booking.Tool?.Zone?.Name ?? "TBD",
            QrCode = $"HVR-{booking.BookingId}-PICKUP-{Guid.NewGuid():N}"[..24],
            Type = HandoverTypeEnum.Pickup, Status = HandoverStatusEnum.PendingQR, CreatedAt = now,
        });
        _db.Handovers.Add(new Handover
        {
            BookingId = booking.BookingId, ToolId = booking.ToolId,
            BorrowerUserId = booking.BorrowerUserId, LenderUserId = booking.LenderUserId,
            ScheduledAt = booking.ReturnDate.ToDateTime(new TimeOnly(10, 0)),
            Location = booking.Tool?.Zone?.Name ?? "TBD",
            QrCode = $"HVR-{booking.BookingId}-RETURN-{Guid.NewGuid():N}"[..24],
            Type = HandoverTypeEnum.Return, Status = HandoverStatusEnum.PendingQR, CreatedAt = now,
        });

        var url = bookingUrlFactory(booking.BookingId);
        _db.Notifications.Add(new Notification
        {
            UserId = booking.LenderUserId, Type = "Booking", Title = "Booking paid",
            Message = $"Booking #{booking.BookingId} for {booking.Tool?.Name} is paid. Meet the borrower on {booking.PickupDate:yyyy-MM-dd} and scan their QR code to hand over the tool.",
            Priority = NotificationPriorityEnum.High, ActionUrl = url, CreatedAt = now,
        });
        _db.Notifications.Add(new Notification
        {
            UserId = booking.BorrowerUserId, Type = "Payment", Title = "Payment successful",
            Message = $"Booking #{booking.BookingId} confirmed. Rental + deposit of {totalCharge:0} EGP held in escrow. Chat is now open with the owner.",
            Priority = NotificationPriorityEnum.Normal, ActionUrl = url, CreatedAt = now,
        });

        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    public async Task<BookingResult> CancelBookingAsync(int bookingId, int userId)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };

        var now = DateTime.UtcNow;
        var isBorrower = booking.BorrowerUserId == userId;
        var isLender = booking.LenderUserId == userId;
        if (!isBorrower && !isLender) return new BookingResult { Error = "FORBIDDEN" };

        // ---- borrower cancellation matrix ----
        if (isBorrower)
        {
            switch (booking.Status)
            {
                case BookingStatusEnum.Pending:
                    break;
                case BookingStatusEnum.Approved when booking.PaidAt == null: // legacy approved-but-unpaid
                    break;
                case BookingStatusEnum.Approved:
                case BookingStatusEnum.Paid:
                {
                    var settings = await _db.PlatformSettings.FirstOrDefaultAsync();
                    var graceHours = settings?.CancellationGraceHours ?? 2;
                    var feePct = settings?.CancellationFeePercent ?? 20m;
                    var paidAt = booking.PaidAt ?? booking.UpdatedAt;
                    var sameDayStart = booking.PickupDate <= DateOnly.FromDateTime(now);

                    if (sameDayStart)
                        return new BookingResult { Error = "NO_REFUND_SAME_DAY", Booking = booking };

                    decimal fee;
                    if ((now - paidAt).TotalHours <= graceHours)
                        fee = 0m; // grace period — full refund
                    else
                        fee = Math.Round(booking.RentalAmount * feePct / 100m, 2);

                    booking.CancellationFeeAmount = fee;
                    await RefundPaidBookingAsync(booking, fee, "borrower");
                    break;
                }
                default:
                    return new BookingResult { Error = "CANNOT_CANCEL", Booking = booking };
            }
        }
        // ---- lender cancellation: full refund + violation on record ----
        else if (isLender)
        {
            if (booking.Status is not (BookingStatusEnum.Pending or BookingStatusEnum.Approved or BookingStatusEnum.Paid))
                return new BookingResult { Error = "CANNOT_CANCEL", Booking = booking };
            if (booking.Status == BookingStatusEnum.Paid || booking.PaidAt.HasValue)
                await RefundPaidBookingAsync(booking, 0m, "lender");
        }

        booking.Status = BookingStatusEnum.Cancelled;
        booking.CancelledAt = now;
        booking.UpdatedAt = now;

        var slots = await _db.ToolAvailabilities
            .Where(a => a.BookingId == bookingId && a.Status == AvailabilityStatusEnum.Booked)
            .ToListAsync();
        _db.ToolAvailabilities.RemoveRange(slots);

        var other = isBorrower ? booking.LenderUserId : booking.BorrowerUserId;
        _db.Notifications.Add(new Notification
        {
            UserId = other, Type = "Booking", Title = "Booking cancelled",
            Message = $"Booking #{booking.BookingId} for {booking.Tool?.Name} was cancelled by the {(isBorrower ? "borrower" : "owner")}.",
            Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
        });

        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    /// <summary>Refund a paid booking: rental+deposit return to borrower minus fee; fee goes to lender.</summary>
    private async Task RefundPaidBookingAsync(Booking booking, decimal fee, string cancelledBy)
    {
        var now = DateTime.UtcNow;
        var borrower = await _db.Users.FindAsync(booking.BorrowerUserId);
        var lender = await _db.Users.FindAsync(booking.LenderUserId);
        var totalPaid = booking.FinalAmountDue + booking.DepositAmount;
        var refund = totalPaid - fee;
        booking.RefundAmount = refund;

        if (borrower is not null)
        {
            borrower.WalletBalance += refund;
            _db.Transactions.Add(new Transaction
            {
                UserId = borrower.UserId, BookingId = booking.BookingId,
                Type = TransactionTypeEnum.Refund, Amount = refund, BalanceAfter = borrower.WalletBalance,
                Status = TransactionStatusEnum.Completed,
                Description = $"Cancellation refund — booking #{booking.BookingId} (fee {fee:0.00} EGP)",
                Reference = $"CAN-{booking.BookingId}", CreatedAt = now,
            });
        }
        if (fee > 0 && lender is not null)
        {
            lender.WalletBalance += fee;
            _db.Transactions.Add(new Transaction
            {
                UserId = lender.UserId, BookingId = booking.BookingId,
                Type = TransactionTypeEnum.Credit, Amount = fee, BalanceAfter = lender.WalletBalance,
                Status = TransactionStatusEnum.Completed,
                Description = $"Cancellation fee — booking #{booking.BookingId}",
                Reference = $"CANFEE-{booking.BookingId}", CreatedAt = now,
            });
        }
        booking.DepositStatus = DepositStatusEnum.Refunded;
        var dep = await _db.Deposits.FirstOrDefaultAsync(d => d.BookingId == booking.BookingId);
        if (dep is not null) dep.Status = DepositStatusEnum.Refunded;

        _db.Notifications.Add(new Notification
        {
            UserId = booking.BorrowerUserId, Type = "Booking", Title = "Cancellation refund",
            Message = $"Booking #{booking.BookingId} cancelled. Refund of {refund:0.00} EGP credited (fee {fee:0.00} EGP).",
            Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
        });
    }

    public async Task<BookingResult> RescheduleBookingAsync(int bookingId, int userId,
        DateTime pickupDate, DateTime returnDate)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };
        if (booking.BorrowerUserId != userId && booking.LenderUserId != userId)
            return new BookingResult { Error = "FORBIDDEN" };
        if (!((booking.Status == BookingStatusEnum.Pending && !booking.OwnerApprovedAt.HasValue) ||
              (booking.Status == BookingStatusEnum.Approved && booking.PaidAt == null)))
            return new BookingResult { Error = "CANNOT_RESCHEDULE", Booking = booking };

        var from = DateOnly.FromDateTime(pickupDate);
        var to = DateOnly.FromDateTime(returnDate);
        if (to <= from || (to.DayNumber - from.DayNumber) > (booking.Tool?.MaxBorrowDays ?? 0))
            return new BookingResult { Error = "BAD_DATES", Booking = booking };

        var conflict = await _db.Bookings.AnyAsync(b =>
            b.BookingId != bookingId && b.ToolId == booking.ToolId &&
            (BlockingStatuses.Contains(b.Status) || (b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt != null)) &&
            b.PickupDate < to && b.ReturnDate > from);
        if (conflict) return new BookingResult { Error = "CONFLICT", Booking = booking };

        var oldSlots = await _db.ToolAvailabilities.Where(a => a.BookingId == bookingId).ToListAsync();
        _db.ToolAvailabilities.RemoveRange(oldSlots);
        for (var d = from; d < to; d = d.AddDays(1))
            _db.ToolAvailabilities.Add(new ToolAvailability { ToolId = booking.ToolId, Date = d, Status = AvailabilityStatusEnum.Booked, BookingId = bookingId });

        booking.PickupDate = from;
        booking.ReturnDate = to;
        booking.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    /// <summary>Either party ends the rental early — return date moves to today, QR return flow proceeds normally.</summary>
    public async Task<BookingResult> EndRentalEarlyAsync(int bookingId, int userId)
    {
        var b = await _db.Bookings.FirstOrDefaultAsync(x => x.BookingId == bookingId);
        if (b is null) return new BookingResult { Error = "NOT_FOUND" };
        if (b.BorrowerUserId != userId && b.LenderUserId != userId)
            return new BookingResult { Error = "FORBIDDEN" };
        if (b.Status != BookingStatusEnum.Active)
            return new BookingResult { Error = "INVALID_STATE", Booking = b };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (b.ReturnDate <= today) return new BookingResult { Error = "ALREADY_DUE", Booking = b };

        b.ReturnDate = today;
        b.UpdatedAt = DateTime.UtcNow;
        var otherId = b.BorrowerUserId == userId ? b.LenderUserId : b.BorrowerUserId;
        _db.Notifications.Add(new Notification
        {
            UserId = otherId, Type = "Booking", Title = "Rental ended early",
            Message = $"The other party ended booking #{b.BookingId} early — return is due today.",
            Priority = NotificationPriorityEnum.High, CreatedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = b };
    }

    public async Task<BookingResult> ReportNoShowAsync(int bookingId, int reporterUserId, string evidenceUrl, string? note)
    {
        var booking = await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);
        if (booking is null) return new BookingResult { Error = "NOT_FOUND" };
        if (booking.BorrowerUserId != reporterUserId && booking.LenderUserId != reporterUserId)
            return new BookingResult { Error = "FORBIDDEN" };
        if (booking.Status != BookingStatusEnum.Paid && !(booking.Status == BookingStatusEnum.Approved && booking.PaidAt.HasValue))
            return new BookingResult { Error = "INVALID_STATE", Booking = booking };

        var now = DateTime.UtcNow;
        var absentParty = booking.BorrowerUserId == reporterUserId
            ? booking.LenderUserId : booking.BorrowerUserId;

        // flag the booking for librarian review; money stays held until decision
        _db.Notifications.Add(new Notification
        {
            UserId = absentParty, Type = "Booking", Title = "No-show reported",
            Message = $"The other party reported that you did not show up for booking #{booking.BookingId} ({booking.Tool?.Name}). The librarian will review the evidence.",
            Priority = NotificationPriorityEnum.High, CreatedAt = now,
        });
        _db.Notifications.Add(new Notification
        {
            UserId = booking.LenderUserId == reporterUserId ? booking.BorrowerUserId : booking.LenderUserId,
            Type = "System", Title = "No-show report filed",
            Message = $"A no-show was reported on booking #{booking.BookingId}. Evidence: {evidenceUrl}",
            Priority = NotificationPriorityEnum.High,
            ActionUrl = $"/Library/Disputes", CreatedAt = now,
        });

        await _disputes.OpenDisputeAsync(bookingId, reporterUserId, DisputeTypeEnum.NoShow,
            $"No-show reported. Evidence: {evidenceUrl}" + (string.IsNullOrWhiteSpace(note) ? "" : $" — {note}"),
            againstUserId: absentParty);
        booking.UpdatedAt = now;
        await _db.SaveChangesAsync();
        return new BookingResult { Success = true, Booking = booking };
    }

    public async Task<int> ExpireOverduePendingAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var expired = await _db.Bookings
            .Where(b => b.Status == BookingStatusEnum.Pending && b.PickupDate < today)
            .ToListAsync();
        foreach (var b in expired)
        {
            b.Status = BookingStatusEnum.Expired;
            b.UpdatedAt = DateTime.UtcNow;
            _db.Notifications.Add(new Notification
            {
                UserId = b.BorrowerUserId, Type = "Booking", Title = "Request expired",
                Message = $"Your request for booking #{b.BookingId} expired — the start date passed without owner approval.",
                Priority = NotificationPriorityEnum.Normal, CreatedAt = DateTime.UtcNow,
            });
        }
        if (expired.Count > 0) await _db.SaveChangesAsync();
        return expired.Count;
    }

    public async Task<int> ExpireUnpaidApprovedAsync()
    {
        var now = DateTime.UtcNow;
        var expired = await _db.Bookings
              .Where(b => (b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt != null ||
                          b.Status == BookingStatusEnum.Approved && b.PaidAt == null) &&
                b.PaymentDeadlineAt != null && b.PaymentDeadlineAt <= now)
            .ToListAsync();
        foreach (var b in expired)
        {
            b.Status = BookingStatusEnum.Expired;
            b.UpdatedAt = now;
            var slots = await _db.ToolAvailabilities.Where(a => a.BookingId == b.BookingId).ToListAsync();
            _db.ToolAvailabilities.RemoveRange(slots);
            _db.Notifications.Add(new Notification
            {
                UserId = b.BorrowerUserId, Type = "Booking", Title = "Payment deadline missed",
                Message = $"Booking #{b.BookingId} expired — payment was not completed within the deadline. The owner may approve another request.",
                Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
            });
            _db.Notifications.Add(new Notification
            {
                UserId = b.LenderUserId, Type = "Booking", Title = "Booking expired unpaid",
                Message = $"Booking #{b.BookingId} expired — the borrower did not pay in time. You can approve another request.",
                Priority = NotificationPriorityEnum.Normal, CreatedAt = now,
            });
        }
        if (expired.Count > 0) await _db.SaveChangesAsync();
        return expired.Count;
    }

    /* ---------------- queries ---------------- */

    public async Task<List<Booking>> GetMyBookingsAsync(int userId) =>
        await _db.Bookings
            .Include(b => b.Tool).ThenInclude(t => t.Category)
            .Include(b => b.Tool).ThenInclude(t => t.Zone)
            .Include(b => b.BorrowerUser)
            .Include(b => b.LenderUser)
            .Where(b => b.BorrowerUserId == userId || b.LenderUserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync();

    public async Task<List<Booking>> GetOwnerRequestsAsync(int ownerUserId) =>
        await _db.Bookings
            .Include(b => b.Tool).ThenInclude(t => t.Category)
            .Include(b => b.BorrowerUser)
            .Where(b => b.LenderUserId == ownerUserId && b.Status == BookingStatusEnum.Pending && b.OwnerApprovedAt == null)
            .OrderBy(b => b.PickupDate)
            .ToListAsync();

    public async Task<Booking?> GetBookingWithPartiesAsync(int bookingId) =>
        await _db.Bookings
            .Include(b => b.Tool).ThenInclude(t => t.Category)
            .Include(b => b.Tool).ThenInclude(t => t.Zone)
            .Include(b => b.BorrowerUser).ThenInclude(u => u.Role)
            .Include(b => b.LenderUser).ThenInclude(u => u.Role)
            .Include(b => b.Handovers)
            .Include(b => b.Promotion)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);

    public async Task<Booking?> GetBookingForCheckoutAsync(int bookingId) =>
        await _db.Bookings.Include(b => b.Tool).ThenInclude(t => t.Category)
            .Include(b => b.Promotion)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);

    public async Task<Booking?> GetBookingForDisputeAsync(int bookingId) =>
        await _db.Bookings.Include(b => b.Tool).ThenInclude(t => t.Category)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);

    public async Task<Booking?> GetBookingForClaimAsync(int bookingId, bool includeZone)
    {
        var q = _db.Bookings.Include(b => b.Tool).AsQueryable();
        if (includeZone) q = q.Include(b => b.Tool).ThenInclude(t => t.Zone);
        return await q.FirstOrDefaultAsync(b => b.BookingId == bookingId);
    }

    public async Task<Booking?> GetBookingForDamageAsync(int bookingId) =>
        await _db.Bookings.Include(b => b.Tool)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId);

    public async Task<List<Booking>> GetAllBookingsAsync(string? status)
    {
        var q = _db.Bookings
            .Include(b => b.Tool).Include(b => b.BorrowerUser).Include(b => b.LenderUser)
            .AsQueryable();
        if (!string.IsNullOrEmpty(status) && status != "All"
            && Enum.TryParse<BookingStatusEnum>(status, out var bookingStatus))
            q = q.Where(b => b.Status == bookingStatus);
        return await q.OrderByDescending(b => b.CreatedAt).Take(200).ToListAsync();
    }
}
