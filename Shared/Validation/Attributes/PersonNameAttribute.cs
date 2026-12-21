using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using AMZN.Shared.Limits;

namespace AMZN.Shared.Validation.Attributes;

// jQuery Unobtrusive компилирует шаблон без флага Unicode и не распознаёт \p{L}.
// Формат имени проверяем на сервере, а длину и обязательность — также в браузере.
public sealed class PersonNameAttribute : ValidationAttribute
{
    public PersonNameAttribute() : base(ValidationMessages.PersonNameFormat) { }

    public override bool IsValid(object? value)
    {
        return value is null or "" || value is string name && Regex.IsMatch(name, UserLimits.PersonNamePattern);
    }
}
