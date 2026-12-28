using System.ComponentModel.DataAnnotations;
using System.Text;

namespace AMZN.Shared.Validation.Attributes;

// У BCrypt лимит в байтах. Например, кириллическая буква занимает больше одного байта.
public sealed class PasswordByteLengthAttribute : ValidationAttribute
{
    private const int MaxBytes = 72;

    public PasswordByteLengthAttribute() : base($"Use a shorter password (up to {MaxBytes} UTF-8 bytes).") { }

    public override bool IsValid(object? value) =>
        value is not string password || Encoding.UTF8.GetByteCount(password) <= MaxBytes;
}
