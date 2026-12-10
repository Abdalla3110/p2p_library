// CHANGED: six-digit email OTP contract for account confirmation and password reset.
using DAL.Models.Entities;

namespace BLL.Interfaces;

public enum OtpIssueResult { Sent, Throttled, Failed }
public enum OtpVerifyResult { Valid, Invalid, Expired, TooManyAttempts, NoCode }

public interface IEmailOtpService
{
    Task<OtpIssueResult> IssueAsync(User user, string purpose);
    Task<OtpVerifyResult> VerifyAsync(User user, string purpose, string code);
    Task ClearAsync(User user);
}
