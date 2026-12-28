using System.ComponentModel.DataAnnotations;
using AMZN.Shared.Limits;
using AMZN.Shared.Validation;
using AMZN.Shared.Validation.Attributes;

namespace AMZN.DTOs.Account;

public sealed class ChangePasswordRequestDto
{
    [Display(Name = "Current password")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(UserLimits.PasswordMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";

    [Display(Name = "New password")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(UserLimits.PasswordMaxLength, MinimumLength = UserLimits.PasswordMinLength, ErrorMessage = ValidationMessages.LengthRange)]
    [RegularExpression(UserLimits.PasswordPattern, ErrorMessage = ValidationMessages.PasswordFormat)]
    [PasswordByteLength]
    [DataType(DataType.Password)]
    public string NewPassword { get; set; } = "";

    [Display(Name = "Confirm new password")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match")]
    [DataType(DataType.Password)]
    public string ConfirmNewPassword { get; set; } = "";
}
