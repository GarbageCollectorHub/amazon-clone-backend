using AMZN.DTOs.Account;

namespace AMZN.Models.User;

public sealed class ProfilePage(ProfileResponseDto profile, UpdateProfileRequestDto? form = null)
{
    public ProfileResponseDto Profile { get; } = profile;
    public ChangeEmailRequestDto Email { get; } = new();
    public ChangePasswordRequestDto Password { get; } = new();

    // После ошибки показываем в окне введённые значения, а в карточке — сохранённые.
    public UpdateProfileRequestDto Form { get; } = form ?? new()
    {
        FirstName = profile.FirstName,
        LastName = profile.LastName,
        BirthDate = profile.BirthDate,
        PhoneNumber = profile.PhoneNumber
    };
}
