using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using BLL.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _db;
    private readonly UserManager<User> _userManager;

    public UserService(AppDbContext db, UserManager<User> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<User?> GetProfileAsync(int userId) =>
        await _db.Users.Include(u => u.Zone).FirstOrDefaultAsync(u => u.Id == userId);

    public async Task<User?> GetPublicProfileAsync(int userId) =>
        await _db.Users.Include(u => u.Role).Include(u => u.Zone)
            .FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);

    public async Task<MemberDashboard> GetDashboardAsync(int userId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var activeStatuses = new[] { BookingStatusEnum.Pending, BookingStatusEnum.Approved, BookingStatusEnum.Paid, BookingStatusEnum.Active };
        return new MemberDashboard
        {
            User = await _db.Users.Include(u => u.Zone).FirstOrDefaultAsync(u => u.Id == userId),
            MyToolsCount = await _db.Tools.CountAsync(t => t.OwnerUserId == userId && t.IsActive),
            ActiveLoans = await _db.Bookings.CountAsync(b => b.BorrowerUserId == userId && activeStatuses.Contains(b.Status)),
            ActiveLends = await _db.Bookings.CountAsync(b => b.LenderUserId == userId && activeStatuses.Contains(b.Status)),
            Upcoming = await _db.Bookings.Include(b => b.Tool)
                .Where(b => b.BorrowerUserId == userId && (b.Status == BookingStatusEnum.Paid || (b.Status == BookingStatusEnum.Approved && b.PaidAt.HasValue)) && b.PickupDate >= today)
                .OrderBy(b => b.PickupDate).Take(5).ToListAsync(),
            Notifications = await _db.Notifications.Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt).Take(5).ToListAsync(),
        };
    }

    private static readonly string[] KycImageExts = { ".jpg", ".jpeg", ".png", ".webp" };

    public async Task<string?> SaveKycPhotoAsync(int userId, IFormFile file, string prefix)
    {
        if (file.Length == 0 || !KycImageExts.Contains(Path.GetExtension(file.FileName).ToLowerInvariant()))
            return null;
        // KYC images are private — stored outside wwwroot, served only via the secured Library/KycImage endpoint
        var dir = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "kyc", userId.ToString());
        Directory.CreateDirectory(dir);
        var fname = $"{prefix}-{Guid.NewGuid():N}{Path.GetExtension(file.FileName)}";
        await using (var fs = File.Create(Path.Combine(dir, fname)))
            await file.CopyToAsync(fs);
        return $"App_Data/kyc/{userId}/{fname}";
    }

    public async Task<(bool Ok, string? Error)> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return (false, "NOT_FOUND");
        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
            return (false, result.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "WRONG_PASSWORD"
                : string.Join(" ", result.Errors.Select(e => e.Description)));
        return (true, null);
    }

    public async Task UpdateProfileAsync(int userId, ProfileViewModel model,
        string? kycIdPath, string? kycSelfiePath, string? kycIdBackPath, string? kycNationalId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return;

        user.FullName = model.FullName.Trim();
        user.Phone = model.Phone;
        user.Bio = model.Bio;
        user.AvatarUrl = model.AvatarUrl;
        user.ZoneId = model.ZoneId;
        user.EmailNotificationsEnabled = model.EmailNotificationsEnabled;
        user.SmsNotificationsEnabled = model.SmsNotificationsEnabled;
        user.PushNotificationsEnabled = model.PushNotificationsEnabled;

        var kycChanged = false;
        if (kycIdPath is not null) { user.KycIdPhotoUrl = kycIdPath; kycChanged = true; }
        if (kycSelfiePath is not null) { user.KycSelfiePhotoUrl = kycSelfiePath; kycChanged = true; }

        // KycDocument audit trail — keep latest submission with all three images
        if (kycIdPath is not null || kycSelfiePath is not null || kycIdBackPath is not null)
        {
            var doc = await _db.KycDocuments
                .Where(d => d.UserId == userId && d.Status == KycStatusEnum.Pending)
                .OrderByDescending(d => d.KycDocumentId).FirstOrDefaultAsync()
                ?? new KycDocument { UserId = userId, CreatedAt = DateTime.UtcNow };
            doc.IdCardFrontPath = kycIdPath ?? user.KycIdPhotoUrl ?? string.Empty;
            doc.SelfiePath = kycSelfiePath ?? user.KycSelfiePhotoUrl ?? string.Empty;
            doc.IdCardBackPath = kycIdBackPath ?? doc.IdCardBackPath;
            if (doc.KycDocumentId == 0) _db.KycDocuments.Add(doc);
        }
        if (!string.IsNullOrWhiteSpace(kycNationalId))
        {
            user.KycNationalId = kycNationalId.Trim();
            kycChanged = true;
        }
        if (kycChanged && user.KycStatus != KycStatusEnum.Approved)
            user.KycStatus = KycStatusEnum.Pending;

        await _db.SaveChangesAsync();
    }

    public async Task<decimal> TopUpAsync(int userId, decimal amount)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null || amount <= 0) return user?.WalletBalance ?? 0;
        user.WalletBalance += amount;
        _db.Transactions.Add(new Transaction
        {
            UserId = userId, Type = TransactionTypeEnum.Payment, Amount = amount,
            BalanceAfter = user.WalletBalance, Status = TransactionStatusEnum.Completed,
            Description = "Wallet top-up (simulated payment)", Reference = $"TOP-{Guid.NewGuid():N}"[..12],
            CreatedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();
        return user.WalletBalance;
    }

    /// <summary>Pay outstanding debts from wallet balance (oldest deadline first).</summary>
    public async Task<(bool Ok, string? Error, decimal Paid)> PayDebtAsync(int userId, decimal amount)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return (false, "NOT_FOUND", 0);
        if (user.DebtBalance <= 0) return (false, "NO_DEBT", 0);
        if (user.IsFrozen) return (false, "FROZEN", 0);
        var pay = Math.Min(amount, Math.Min(user.DebtBalance, user.WalletBalance));
        if (pay <= 0) return (false, "INSUFFICIENT", 0);

        var now = DateTime.UtcNow;
        var debts = await _db.Debts.Where(d => d.UserId == userId && d.Status == DebtStatusEnum.Active)
            .OrderBy(d => d.DeadlineAt).ToListAsync();
        var remaining = pay;
        foreach (var debt in debts)
        {
            if (remaining <= 0) break;
            var applied = Math.Min(remaining, debt.Amount);
            debt.Amount -= applied;
            remaining -= applied;
            if (debt.Amount <= 0) { debt.Status = DebtStatusEnum.Paid; debt.PaidAt = now; }
        }
        user.DebtBalance -= pay;
        user.WalletBalance -= pay;
        _db.Transactions.Add(new Transaction
        {
            UserId = userId, Type = TransactionTypeEnum.DebtPayment, Amount = -pay,
            BalanceAfter = user.WalletBalance, Status = TransactionStatusEnum.Completed,
            Description = "Debt payment", Reference = $"DBT-{Guid.NewGuid():N}"[..12], CreatedAt = now,
        });
        await _db.SaveChangesAsync();
        return (true, null, pay);
    }

    /// <summary>
    /// Withdraw available balance only: wallet minus debt minus escrow-held deposits.
    /// Frozen/suspended users cannot withdraw. Outstanding debt is settled first.
    /// </summary>
    public async Task<(bool Ok, string? Error, decimal PaidOut, decimal DebtSettled)> WithdrawAsync(int userId, decimal amount)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return (false, "NOT_FOUND", 0, 0);
        if (user.IsFrozen) return (false, "FROZEN", 0, 0);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var suspended = await _db.UserSuspensions.AnyAsync(s =>
            s.UserId == userId && s.Status == SuspensionStatusEnum.Active &&
            (s.EndDate == null || s.EndDate >= today));
        if (suspended) return (false, "SUSPENDED", 0, 0);
        if (amount <= 0) return (false, "BAD_AMOUNT", 0, 0);

        var held = await _db.Deposits
            .Where(d => d.Status == DepositStatusEnum.Held && d.Booking.BorrowerUserId == userId)
            .SumAsync(d => (decimal?)d.Amount) ?? 0m;
        var available = user.WalletBalance - user.DebtBalance - held;
        if (amount > available)
            return (false, $"EXCEEDS:{available:0.00}", 0, 0);

        var now = DateTime.UtcNow;
        var debtSettled = Math.Min(amount, user.DebtBalance);
        if (debtSettled > 0)
        {
            var debts = await _db.Debts
                .Where(d => d.UserId == userId && d.Status == DebtStatusEnum.Active)
                .OrderBy(d => d.DeadlineAt).ToListAsync();
            var remaining = debtSettled;
            foreach (var debt in debts)
            {
                if (remaining <= 0) break;
                var pay = Math.Min(remaining, debt.Amount);
                debt.Amount -= pay;
                remaining -= pay;
                if (debt.Amount <= 0) { debt.Status = DebtStatusEnum.Paid; debt.PaidAt = now; }
            }
            user.DebtBalance -= debtSettled;
        }

        var paidOut = amount - debtSettled;
        user.WalletBalance -= amount;
        _db.Transactions.Add(new Transaction
        {
            UserId = userId, Type = TransactionTypeEnum.Payment, Amount = -amount,
            BalanceAfter = user.WalletBalance, Status = TransactionStatusEnum.Completed,
            Description = $"Wallet withdrawal — {paidOut:0.00} paid out" +
                (debtSettled > 0 ? $", {debtSettled:0.00} applied to debt" : ""),
            Reference = $"WDR-{Guid.NewGuid():N}"[..12], CreatedAt = now,
        });
        await _db.SaveChangesAsync();
        return (true, null, paidOut, debtSettled);
    }

    public async Task<(List<Rating> Ratings, double Average)> GetRatingsAsync(int userId)
    {
        var ratings = await _db.Ratings
            .Where(r => r.RatedUserId == userId)
            .OrderByDescending(r => r.CreatedAt).Take(50).ToListAsync();
        var avg = ratings.Count > 0 ? ratings.Average(r => r.Rating1) : 0;
        return (ratings, avg);
    }

    public async Task<(int Count, decimal Earned)?> GetReferralStatsAsync(int userId)
    {
        var refs = await _db.Referrals.Where(r => r.ReferrerUserId == userId).ToListAsync();
        if (refs.Count == 0) return null;
        return (refs.Count, refs.Sum(r => r.CreditAmount));
    }

    public async Task<List<Referral>> GetReferralListAsync(int userId) =>
        await _db.Referrals.Include(r => r.ReferredUser)
            .Where(r => r.ReferrerUserId == userId).OrderByDescending(r => r.CreatedAt).ToListAsync();

    public async Task<decimal> GetWalletBalanceAsync(int userId) =>
        await _db.Users.Where(u => u.Id == userId).Select(u => u.WalletBalance).FirstOrDefaultAsync();

    public async Task<(List<Transaction> Transactions, decimal Balance)?> GetWalletAsync(int userId)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return null;
        var txns = await _db.Transactions.Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt).Take(100).ToListAsync();
        return (txns, user.WalletBalance);
    }

    /* ---------------- library admin: users / KYC / suspensions ---------------- */

    public async Task<List<User>> GetUsersForKycAsync(string? kyc)
    {
        var q = _db.Users.Include(u => u.Role).Include(u => u.Zone).AsQueryable();
        if (!string.IsNullOrEmpty(kyc) && kyc != "All"
            && Enum.TryParse<KycStatusEnum>(kyc, out var kycStatus))
            q = q.Where(u => u.KycStatus == kycStatus);
        return await q.OrderByDescending(u => u.JoinedAt).Take(200).ToListAsync();
    }

    /// <summary>
    /// Resolve a private KYC image for the assigned zone librarian (or admin) only.
    /// Files live in App_Data/kyc outside wwwroot — never publicly reachable.
    /// </summary>
    public async Task<(bool Ok, string? Error, string? FilePath, string? ContentType)> GetKycImageAsync(
        int targetUserId, string type, int requesterUserId, bool requesterIsAdmin)
    {
        var target = await _db.Users.Include(u => u.Zone).FirstOrDefaultAsync(u => u.Id == targetUserId);
        if (target is null) return (false, "NOT_FOUND", null, null);

        // Staff reviewing the KYC queue must be able to open the documents. The queue itself is
        // not scoped by zone, so a zone that has no assigned librarian must not lock the queue out:
        // anyone in the librarian role (or an admin) may view it. Once a zone does have an assigned
        // librarian, only that librarian (or an admin) can open that member's documents.
        var allowed = requesterIsAdmin ||
            target.Zone is null ||
            target.Zone.LibrarianUserId is null ||
            (target.Zone.LibrarianUserId == requesterUserId);
        if (!allowed) return (false, "FORBIDDEN", null, null);

        string? stored = type switch
        {
            "id" => target.KycIdPhotoUrl,
            "selfie" => target.KycSelfiePhotoUrl,
            "back" => (await _db.KycDocuments
                .Where(d => d.UserId == targetUserId)
                .OrderByDescending(d => d.KycDocumentId)
                .Select(d => d.IdCardBackPath).FirstOrDefaultAsync()),
            _ => null
        };
        if (string.IsNullOrEmpty(stored)) return (false, "NOT_FOUND", null, null);

        // stored format: App_Data/kyc/{userId}/{file} — validate strictly
        var prefix = $"App_Data/kyc/{targetUserId}/";
        if (!stored.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || stored.Contains(".."))
            return (false, "NOT_FOUND", null, null);

        var physical = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), stored.Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "kyc"));
        if (!physical.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(physical))
            return (false, "NOT_FOUND", null, null);

        var ext = Path.GetExtension(physical).ToLowerInvariant();
        var contentType = ext switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };
        return (true, null, physical, contentType);
    }

    public async Task ReviewKycAsync(int userId, bool approve, int reviewerUserId)
    {
        var u = await _db.Users.FindAsync(userId);
        if (u is null) return;
        u.KycStatus = approve ? KycStatusEnum.Approved : KycStatusEnum.Rejected;
        u.IsVerified = approve;
        u.KycReviewedByUserId = reviewerUserId;
        u.KycReviewedAt = DateTime.UtcNow;
        var doc = await _db.KycDocuments.Where(d => d.UserId == userId)
            .OrderByDescending(d => d.KycDocumentId).FirstOrDefaultAsync();
        if (doc is not null)
        {
            doc.Status = u.KycStatus;
            doc.ReviewedByLibrarianId = reviewerUserId;
            doc.ReviewedAt = DateTime.UtcNow;
        }
        _db.Notifications.Add(new Notification
        {
            UserId = u.Id, Type = "System",
            Title = approve ? "KYC verified" : "KYC rejected",
            Message = approve ? "Your identity verification was approved." : "Your identity verification was rejected. Contact support.",
            Priority = approve ? NotificationPriorityEnum.Normal : NotificationPriorityEnum.High, CreatedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();
    }

    public async Task<List<UserSuspension>> GetSuspensionsAsync() =>
        await _db.UserSuspensions
            .Include(s => s.User).Include(s => s.CreatedByUser)
            .OrderByDescending(s => s.CreatedAt).ToListAsync();

    public async Task<List<User>> GetActiveUsersAsync() =>
        await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName).ToListAsync();

    public async Task<string?> SuspendUserAsync(int userId, SuspensionReasonEnum reason, string? description, int? days, int staffUserId)
    {
        if (userId == staffUserId) return "SELF";
        _db.UserSuspensions.Add(new UserSuspension
        {
            UserId = userId,
            Type = days.HasValue ? SuspensionTypeEnum.Temporary : SuspensionTypeEnum.Permanent,
            Reason = reason,
            ReasonDescription = description,
            StartDate = DateOnly.FromDateTime(DateTime.Today),
            EndDate = days.HasValue ? DateOnly.FromDateTime(DateTime.Today.AddDays(days.Value)) : null,
            Status = SuspensionStatusEnum.Active,
            CreatedByUserId = staffUserId,
            CreatedAt = DateTime.UtcNow,
        });
        var user = await _db.Users.FindAsync(userId);
        if (user is not null)
        {
            user.IsActive = false;
            _db.Notifications.Add(new Notification
            {
                UserId = userId, Type = "System", Title = "Account suspended",
                Message = $"Your account was suspended: {reason}. Contact support for details.",
                Priority = NotificationPriorityEnum.Emergency, CreatedAt = DateTime.UtcNow,
            });
        }
        await _db.SaveChangesAsync();
        return null;
    }

    public async Task LiftSuspensionAsync(int suspensionId, int staffUserId)
    {
        var s = await _db.UserSuspensions.Include(x => x.User).FirstOrDefaultAsync(x => x.SuspensionId == suspensionId);
        if (s is null) return;
        s.Status = SuspensionStatusEnum.Lifted;
        s.LiftedAt = DateTime.UtcNow;
        s.LiftedByUserId = staffUserId;
        if (s.User is not null &&
            !await _db.UserSuspensions.AnyAsync(x => x.UserId == s.UserId && x.SuspensionId != suspensionId && x.Status == SuspensionStatusEnum.Active))
            s.User.IsActive = true;
        await _db.SaveChangesAsync();
    }
}
