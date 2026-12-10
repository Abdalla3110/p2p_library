// CHANGED: added ConfirmEmailViewModel and ResetWithCodeViewModel for the OTP flow; removed token-based ResetPasswordViewModel.
using System.ComponentModel.DataAnnotations;

namespace BLL.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your email address."), EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password."), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required(ErrorMessage = "Enter your full name."), StringLength(200)]
    [RegularExpression(@"^(?:[^A-Za-z\u0600-\u06FF]*[A-Za-z\u0600-\u06FF]){2,}[^A-Za-z\u0600-\u06FF]*$",
        ErrorMessage = "Enter your full name with at least two letters.")]
    public string FullName { get; set; } = string.Empty;

    // Loose format guard so the browser can reject obvious junk; the authoritative
    // check is PhoneNumber.IsValid in the controller and in AuthService.
    [RegularExpression(@"^[0-9+()\-\s]{10,20}$",
        ErrorMessage = "Enter a valid Egyptian mobile number, like 01012345678.")]
    public string? Phone { get; set; }

    // EmailAddress alone accepts "ali@gmail" and "a@b" (no dot in the domain) and
    // lets a space through to Identity, which then complains about the username.
    // This pattern requires a domain with a dot and a top-level domain.
    [Required(ErrorMessage = "Enter your email address."),
     RegularExpression(@"^[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}$",
        ErrorMessage = "Enter a valid email address, like name@example.com.")]
    public string Email { get; set; } = string.Empty;

    [StringLength(50)]
    public string? ReferralCode { get; set; }

    [Required(ErrorMessage = "Enter a password."), DataType(DataType.Password),
     MinLength(8, ErrorMessage = "Use at least 8 characters.")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Re-enter your password."), DataType(DataType.Password),
     Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;

    public bool AgreeToTerms { get; set; }
}

public class ConfirmEmailViewModel
{
    [Required(ErrorMessage = "Enter the code from the email."),
     StringLength(6, MinimumLength = 6, ErrorMessage = "Enter the 6-digit code from the email.")]
    public string Code { get; set; } = string.Empty;
}

public class ResetWithCodeViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the code from the email."),
     StringLength(6, MinimumLength = 6, ErrorMessage = "Enter the 6-digit code from the email.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter a new password."),
     MinLength(8, ErrorMessage = "Use at least 8 characters."), DataType(DataType.Password)]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Re-enter your new password."),
     Compare(nameof(NewPassword), ErrorMessage = "The two passwords do not match."),
     DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
