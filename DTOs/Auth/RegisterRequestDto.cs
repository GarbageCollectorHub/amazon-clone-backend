using System.ComponentModel.DataAnnotations;
using AMZN.Shared.Limits;
using AMZN.Shared.Validation;
using AMZN.Shared.Validation.Attributes;

namespace AMZN.DTOs.Auth
{
    public class RegisterRequestDto
    {
        

        [Display(Name = "First name")]
        [Required(ErrorMessage = ValidationMessages.Required)]
        [StringLength(UserLimits.PersonNameMaxLength, MinimumLength = UserLimits.PersonNameMinLength, ErrorMessage = ValidationMessages.LengthRange)]
        [PersonName]
        public string FirstName { get; set; } = "";


        [Display(Name = "Last name")]
        [Required(ErrorMessage = ValidationMessages.Required)]
        [StringLength(UserLimits.PersonNameMaxLength, MinimumLength = UserLimits.PersonNameMinLength, ErrorMessage = ValidationMessages.LengthRange)]
        [PersonName]
        public string LastName { get; set; } = "";


        [Display(Name = "Email")]
        [Required(ErrorMessage = ValidationMessages.Required)]
        [EmailAddress(ErrorMessage = ValidationMessages.InvalidFormat)]
        [StringLength(UserLimits.EmailMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
        public string Email { get; set; } = "";


        [Display(Name = "Password")]
        [Required(ErrorMessage = ValidationMessages.Required)]
        [StringLength(UserLimits.PasswordMaxLength, MinimumLength = UserLimits.PasswordMinLength, ErrorMessage = ValidationMessages.LengthRange)]
        [RegularExpression(UserLimits.PasswordPattern, ErrorMessage = ValidationMessages.PasswordFormat)]
        [PasswordByteLength]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";


        [Display(Name = "Password Repeat")]
        [Required(ErrorMessage = ValidationMessages.Required)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match")]
        [DataType(DataType.Password)]
        public string PasswordRepeat { get; set; } = "";



    }
}
