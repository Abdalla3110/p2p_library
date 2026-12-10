// CHANGED: RegisterAsync returns RegisterResult, creates unconfirmed users, issues OTP before referral linking; token methods removed.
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
    private readonly IEmailOtpService _otp;

    public AuthService(AppDbContext db, UserManager<User> userManager, IEmailOtpService otp)
    {
        _db = db;
        _userManager = userManager;
        _otp = otp;
    }

    public async Task<User?> ValidateCredentialsAsync(string email, string password)
    {
        var user = await _userManager.FindByEmailAsync(email);
        if (user is null || !user.IsActive) return null;
        if (!await _userManager.CheckPasswordAsync(user, password)) return null;
        return user;
    }

    /// <summary>Returns a RegisterResult; Success=false only when the account itself could not be created.</summary>
    public async Task<RegisterResult> RegisterAsync(string fullName, string? phone, string email,
        string password, string? referralCode)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _userManager.FindByEmailAsync(normalizedEmail) is not null)
            return new RegisterResult { Error = "An account with this email already exists." };

        var normalizedPhone = PhoneNumber.Normalize(phone);
        if (!string.IsNullOrWhiteSpace(phone) && normalizedPhone is null)
            return new RegisterResult { Error = "Enter a valid Egyptian mobile number, like 01012345678." };
        if (normalizedPhone is not null &&
            await _db.Users.AnyAsync(u => u.Phone == normalizedPhone))
            return new RegisterResult { Error = "This phone number is already registered to another account." };

        var memberRole = await _db.Roles.FirstOrDefaultAsync(r => r.Name == "Member");
        if (memberRole is null) return new RegisterResult { Error = "System roles are not seeded." };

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
            EmailConfirmed = false,
        };

        var createResult = await _userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
            return new RegisterResult
            {
                Error = string.Join(" ", createResult.Errors.Select(e => e.Description)),
                PasswordErrors = createResult.Errors
                    .Where(e => e.Code.StartsWith("Password", StringComparison.Ordinal))
                    .Select(e => e.Description)
                    .ToList(),
            };

        var roleResult = await _userManager.AddToRoleAsync(user, "Member");
        if (!roleResult.Succeeded)
        {
            var deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
                throw new InvalidOperationException(
                    $"Role assignment failed for {normalizedEmail} and the orphaned account could not be deleted. " +
                    $"Role error: {string.Join(" ", roleResult.Errors.Select(e => e.Description))}. " +
                    $"Delete error: {string.Join(" ", deleteResult.Errors.Select(e => e.Description))}.");
            return new RegisterResult { Error = string.Join(" ", roleResult.Errors.Select(e => e.Description)) };
        }

        // issue the confirmation code before referral linking — the account is
        // already in a valid state before any referral is recorded
        var issue = await _otp.IssueAsync(user, "confirm");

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

        return new RegisterResult
        {
            Success = true,
            ConfirmationEmailSent = issue == OtpIssueResult.Sent,
        };
    }

    public async Task<User?> FindByEmailAsync(string email)
        => await _db.Users.FirstOrDefaultAsync(u => u.Email == email.Trim().ToLowerInvariant());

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
