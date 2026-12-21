using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using AMZN.Shared.Limits;
using AMZN.Shared.Validation;
using AMZN.Shared.Validation.Attributes;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace AMZN.DTOs.Account;

// Модель ответа содержит также email, роль и ID. Если клиент пришлёт её целиком,
// отклоняем запрос, чтобы он не принял частичное сохранение за успешное.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class UpdateProfileRequestDto
{
    [Display(Name = "First name")]
    [Required]
    [StringLength(UserLimits.PersonNameMaxLength, MinimumLength = UserLimits.PersonNameMinLength, ErrorMessage = ValidationMessages.LengthRange)]
    [PersonName]
    public string FirstName { get; set; } = "";

    [Display(Name = "Last name")]
    [Required]
    [StringLength(UserLimits.PersonNameMaxLength, MinimumLength = UserLimits.PersonNameMinLength, ErrorMessage = ValidationMessages.LengthRange)]
    [PersonName]
    public string LastName { get; set; } = "";

    // Пустое поле очищает значение. Не переданное поле считаем ошибкой и в JSON, и в форме.
    [JsonRequired, BindRequired]
    [Display(Name = "Phone number")]
    [StringLength(UserLimits.PhoneMaxLength, ErrorMessage = ValidationMessages.MaxLength)]
    [RegularExpression(UserLimits.PhoneNumberPattern, ErrorMessage = ValidationMessages.InvalidFormat)]
    public string? PhoneNumber { get; set; }

    [JsonRequired, BindRequired]
    [Display(Name = "Date of birth")]
    [DataType(DataType.Date)]
    [MinimumAge(UserLimits.ProfileMinAgeYears)]
    public DateOnly? BirthDate { get; set; }
}
