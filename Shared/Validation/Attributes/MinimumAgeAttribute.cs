using System.ComponentModel.DataAnnotations;

namespace AMZN.Shared.Validation.Attributes;

public sealed class MinimumAgeAttribute(int years) : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
            return ValidationResult.Success;

        var clock = validationContext.GetService<TimeProvider>() ?? TimeProvider.System;
        DateOnly today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

        // Сравниваем календарные даты: в день рождения ограничение уже выполнено.
        if (value is DateOnly birthDate && birthDate <= today.AddYears(-years))
            return ValidationResult.Success;

        return new ValidationResult($"You must be at least {years} years old.");
    }
}
