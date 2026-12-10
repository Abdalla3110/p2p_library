// CHANGED: RegisterAsync normalises Egyptian mobile to E.164, validates format, and enforces phone uniqueness.
using System.Security.Cryptography;
using BLL.Helpers;
using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BLL.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly UserManager<User> _userManager;

    public AuthService(AppDbContext db, UserManager<User> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<User?> ValidateCredentialsAsync(string email, string password)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || !user.IsActive) return null;
        if (!await _userManager.CheckPasswordAsync(user, password)) return null;
        return user;
    }

    /// <summary>Returns null on success, or an error message.</summary>
    public async Task<string?> RegisterAsync(string fullName, string? phone, string email,
        string password, string? referralCode)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(normalizedEmail) is not null)
            return "An account with this email already exists.";

        var normalizedPhone = PhoneNumber.Normalize(phone);
        if (!string.IsNullOrWhiteSpace(phone) && normalizedPhone is null)
            return "Enter a valid Egyptian mobile number, like 01012345678.";
        if (normalizedPhone is not null &&
            await _db.Users.AnyAsync(u => u.Phone == normalizedPhone))
            return "This phone number is already registered to another account.";

        var memberRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == "Member");
        if (memberRole is null) return "System roles are not seeded.";

        var user = new User
        {
            UserName = normalizedEmail,
            LockoutEnabled = true,
            RoleId = memberRole.Id,
            FullName = fullName.Trim(),
            Email = normalizedEmail,
            Phone = normalizedPhone,
            KycStatus = KycStatusEnum.Pending,
            Tier = MembershipTierEnum.Member,
            TrustScore = 50,
            IsActive = true,
            ReferralCode = await GenerateReferralCodeAsync(fullName),
            JoinedAt = DateTime.UtcNow,
            EmailConfirmed = true,
            EmailVerificationToken = Guid.NewGuid().ToString("N"),
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
            return string.Join(" ", createResult.Errors.Select(e => e.Description));

        var roleResult = await _userManager.AddToRoleAsync(user, "Member");
        if (!roleResult.Succeeded)
        {
            var deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
                throw new InvalidOperationException(
                    $"Role assignment failed for {normalizedEmail} and the orphaned account could not be deleted. " +
                    $"Role error: {string.Join(" ", roleResult.Errors.Select(e => e.Description))}. " +
                    $"Delete error: {string.Join(" ", deleteResult.Errors.Select(e => e.Description))}.");
            return string.Join(" ", roleResult.Errors.Select(e => e.Description));
        }

        // link referral if the code belongs to an existing user
        if (!string.IsNullOrWhiteSpace(referralCode))
        {
            var referrer = await _db.Users.FirstOrDefaultAsync(u => u.ReferralCode == referralCode.Trim());
            if (referrer is not null && referrer.Id != user.Id)
            {
                _db.Referrals.Add(new Referral
                {
                    ReferrerUserId = referrer.Id,
                    ReferredUserId = user.Id,
                    ReferralCode = referralCode.Trim(),
                    CreditAmount = 100,
                    Status = ReferralStatusEnum.Pending,
                    CreatedAt = DateTime.UtcNow,
                });
                await _db.SaveChangesAsync();
            }
        }

        return null;
    }

    public async Task<User?> FindByEmailAsync(string email)
        => await _db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim().ToLowerInvariant());

    public async Task<User?> FindByResetTokenAsync(string token)
        => await _db.Users.FirstOrDefaultAsync(u =>
            u.PasswordResetToken == token && u.PasswordResetExpiresAt > DateTime.UtcNow);

    public async Task<User?> FindByEmailVerificationTokenAsync(string token)
        => await _db.Users.FirstOrDefaultAsync(u => u.EmailVerificationToken == token);

    public async Task SaveUserAsync(User user) => await _db.SaveChangesAsync();

    public async Task TouchLastActiveAsync(int userId)
    {
        await _db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastActiveAt, DateTime.UtcNow));
    }

    private async Task<string> GenerateReferralCodeAsync(string fullName)
    {
        var prefix = new string(fullName.Where(char.IsLetter).Take(4).ToArray()).ToUpperInvariant();
        if (prefix.Length == 0) prefix = "USER";
        for (var i = 0; i < 20; i++)
        {
            var code = $"{prefix}{RandomNumberGenerator.GetInt32(1000, 9999)}";
            if (!await _db.Users.AnyAsync(u => u.ReferralCode == code)) return code;
        }
        return $"{prefix}{DateTime.UtcNow.Ticks % 10000}";
    }
}
