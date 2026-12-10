// CHANGED: six-digit email OTP issue/verify/clear — hashed storage, per-purpose 60s resend throttle, DEV OTP log.
using System.Security.Cryptography;
using BLL.Interfaces;
using DAL.Data;
using DAL.Models.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BLL.Services;

public class EmailOtpService : IEmailOtpService
{
    private static readonly TimeSpan ResendThrottle = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);
    private const int MaxAttempts = 5;

    private readonly AppDbContext _db;
    private readonly UserManager<User> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<EmailOtpService> _logger;
    private readonly IHostEnvironment _environment;

    public EmailOtpService(AppDbContext db, UserManager<User> userManager,
        IEmailSender emailSender, ILogger<EmailOtpService> logger, IHostEnvironment environment)
    {
        _db = db;
        _userManager = userManager;
        _emailSender = emailSender;
        _logger = logger;
        _environment = environment;
    }

    public async Task<OtpIssueResult> IssueAsync(User user, string purpose)
    {
        var now = DateTime.UtcNow;
        if (user.EmailOtpLastSentAt is not null
            && user.EmailOtpPurpose == purpose
            && now - user.EmailOtpLastSentAt < ResendThrottle)
            return OtpIssueResult.Throttled;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        user.EmailOtpHash = _userManager.PasswordHasher.HashPassword(user, code);
        user.EmailOtpPurpose = purpose;
        user.EmailOtpExpiresAt = now + CodeLifetime;
        user.EmailOtpAttempts = 0;
        await _db.SaveChangesAsync();

        if (_environment.IsDevelopment())
            _logger.LogWarning("DEV OTP {Purpose} for {Email}: {Code}", purpose, user.Email, code);

        var (subject, html, text) = purpose switch
        {
            "reset" => (
                "Your password reset code",
                $"<p>Your password reset code is <strong>{code}</strong>. It expires in 10 minutes.</p>",
                $"Your password reset code is {code}. It expires in 10 minutes."),
            _ => (
                "Confirm your email address",
                $"<p>Your confirmation code is <strong>{code}</strong>. It expires in 10 minutes.</p>",
                $"Your confirmation code is {code}. It expires in 10 minutes."),
        };

        var sent = await _emailSender.SendAsync(user.Email!, user.FullName, subject, html, text);
        if (sent)
        {
            user.EmailOtpLastSentAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return OtpIssueResult.Sent;
        }

        // failed send: clear every OTP field so no undelivered code sits in the
        // database and an immediate resend is allowed (no throttle recorded)
        user.EmailOtpHash = null;
        user.EmailOtpExpiresAt = null;
        user.EmailOtpPurpose = null;
        user.EmailOtpAttempts = 0;
        await _db.SaveChangesAsync();
        return OtpIssueResult.Failed;
    }

    public async Task<OtpVerifyResult> VerifyAsync(User user, string purpose, string code)
    {
        if (user.EmailOtpHash is null || user.EmailOtpPurpose != purpose)
            return OtpVerifyResult.NoCode;

        if (user.EmailOtpExpiresAt is null || user.EmailOtpExpiresAt < DateTime.UtcNow)
        {
            await ClearAsync(user);
            return OtpVerifyResult.Expired;
        }

        user.EmailOtpAttempts++;
        await _db.SaveChangesAsync();

        if (user.EmailOtpAttempts > MaxAttempts)
        {
            await ClearAsync(user);
            return OtpVerifyResult.TooManyAttempts;
        }

        var result = _userManager.PasswordHasher.VerifyHashedPassword(user, user.EmailOtpHash, code);
        if (result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded)
        {
            await ClearAsync(user);
            return OtpVerifyResult.Valid;
        }

        return OtpVerifyResult.Invalid;
    }

    public async Task ClearAsync(User user)
    {
        user.EmailOtpHash = null;
        user.EmailOtpExpiresAt = null;
        user.EmailOtpPurpose = null;
        user.EmailOtpAttempts = 0;
        await _db.SaveChangesAsync();
    }
}
