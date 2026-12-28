using System.ComponentModel.DataAnnotations;
using AMZN.Shared.Limits;
using AMZN.Shared.Validation;

namespace AMZN.DTOs.Account;

public sealed class DeleteAccountRequestDto
{
    [Display(Name = "Current password")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(UserLimits.PasswordMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    [DataType(DataType.Password)]
    public string CurrentPassword { get; set; } = "";
}
