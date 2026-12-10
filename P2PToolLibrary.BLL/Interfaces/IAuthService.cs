// CHANGED: RegisterAsync returns RegisterResult; token-based lookup/save methods removed (OTP flow replaces them).
using DAL.Models.Entities;

namespace BLL.Interfaces;

public class RegisterResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public bool ConfirmationEmailSent { get; set; }
}

public interface IAuthService
{
    Task<User?> ValidateCredentialsAsync(string email, string password);
    Task<RegisterResult> RegisterAsync(string fullName, string? phone, string email, string password, string? referralCode);
    Task<User?> FindByEmailAsync(string email);
    Task TouchLastActiveAsync(int userId);
}
