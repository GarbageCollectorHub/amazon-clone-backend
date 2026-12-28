namespace AMZN.Services.Account;

public enum AccountChangeResult
{
    Success,
    UserNotFound,
    IncorrectPassword,
    EmailTaken,
    EmailUnchanged,
    PasswordUnchanged
}

public static class AccountChangeMessages
{
    public static string GetErrorMessage(this AccountChangeResult result) => result switch
    {
        AccountChangeResult.UserNotFound => "User not found.",
        AccountChangeResult.IncorrectPassword => "Current password is incorrect.",
        AccountChangeResult.EmailTaken => "This email is already in use.",
        AccountChangeResult.EmailUnchanged => "Enter a different email.",
        AccountChangeResult.PasswordUnchanged => "Choose a different password.",
        _ => throw new ArgumentOutOfRangeException(nameof(result))
    };
}
