// CHANGED: real validation on Add User (password policy regex, role/zone required) and Egyptian mobile format on Phone.
using System.ComponentModel.DataAnnotations;
using DAL.Models.Entities.Enums;

namespace BLL.ViewModels;

public class PromotionFormViewModel
{
    public int PromotionId { get; set; }

    [Required, StringLength(50)]
    public string Code { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    public DiscountTypeEnum DiscountType { get; set; } = DiscountTypeEnum.Percentage;

    [Range(0, 100)]
    public decimal? DiscountPercentage { get; set; }

    [Range(0, 100000)]
    public decimal? DiscountAmount { get; set; }

    public int? CategoryId { get; set; }

    [Required]
    public DateOnly StartDate { get; set; }

    public DateOnly? EndDate { get; set; }

    [Range(1, 100000)]
    public int? MaxUses { get; set; }

    [Required]
    public PromotionStatusEnum Status { get; set; } = PromotionStatusEnum.Active;
}

public class AdminUserFormViewModel
{
    [Required, StringLength(200)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [StringLength(30)]
    [RegularExpression(@"^(?:\+?20|0020|0)?1[0125]\d{8}$",
        ErrorMessage = "Enter a valid Egyptian mobile number, like 01012345678.")]
    public string? Phone { get; set; }

    [Required]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^\da-zA-Z]).{6,}$",
        ErrorMessage = "Password must be at least 6 characters and include an uppercase letter, a lowercase letter, a number, and a symbol.")]
    public string Password { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Select a role.")]
    public int RoleId { get; set; }

    [Required(ErrorMessage = "Select a zone.")]
    public int? ZoneId { get; set; }
}
