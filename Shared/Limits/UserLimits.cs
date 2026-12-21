namespace AMZN.Shared.Limits;

public static class UserLimits
{
    public const int EmailMaxLength = 128;

    public const int PersonNameMinLength = 2;
    public const int PersonNameMaxLength = 64;
    public const string PersonNamePattern = @"^[\p{L}\p{M}]+(?:[ '\-][\p{L}\p{M}]+)*$";

    public const int PasswordMinLength = 8;
    public const int PasswordMaxLength = 72;
    public const string PasswordPattern = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).+$";

    // Международный формат: знак + и до 15 цифр.
    public const int PhoneMaxLength = 16;
    public const int ProfileMinAgeYears = 18;
    public const string PhoneNumberPattern = @"^\+[1-9][0-9]{1,14}$";
}
