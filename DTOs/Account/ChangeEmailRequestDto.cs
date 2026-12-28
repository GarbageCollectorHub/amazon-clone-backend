using System.ComponentModel.DataAnnotations;
using AMZN.Shared.Limits;
using AMZN.Shared.Validation;

namespace AMZN.DTOs.Account;

public sealed class ChangeEmailRequestDto
{
    [Display(Name = "New email")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [EmailAddress(ErrorMessage = ValidationMessages.InvalidFormat)]
    [StringLength(UserLimits.EmailMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    public string NewEmail { get; set; } = "";

    [Display(Name = "Current password")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(UserLimits.PasswordMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
}
