// CHANGED: RegisterViewModel Phone uses the Egyptian mobile regex so the public page shows the inline error.
using System.ComponentModel.DataAnnotations;

namespace BLL.ViewModels;

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    [Required, StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    [RegularExpression(@"^(?:\+?20|0020|0)?1[0125]\d{8}$",
        ErrorMessage = "Enter a valid Egyptian mobile number, like 01012345678.")]
    public string? Phone { get; set; }

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [StringLength(50)]
    public string? ReferralCode { get; set; }

    [Required, DataType(DataType.Password), MinLength(8)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = string.Empty;

    public bool AgreeToTerms { get; set; }
}

public class ResetPasswordViewModel
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required, MinLength(8), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare(nameof(Password)), DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}
