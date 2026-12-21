using System.Globalization;

namespace AMZN.Models.User;

public sealed record UserAvatarModel(string? FirstName, string? LastName, string? Email)
{
    public string FullName => $"{FirstName} {LastName}".Trim();

    public string Initials
    {
        get
        {
            string initials = Initial(FirstName) + Initial(LastName);
            if (initials.Length > 0)
                return initials;

            // В токенах, выданных до появления профиля, есть только email.
            return string.IsNullOrWhiteSpace(Email) ? "?" : Initial(Email);
        }
    }

    private static string Initial(string? value) => string.IsNullOrWhiteSpace(value)
        ? ""
        : StringInfo.GetNextTextElement(value.Trim()).ToUpperInvariant();
}
