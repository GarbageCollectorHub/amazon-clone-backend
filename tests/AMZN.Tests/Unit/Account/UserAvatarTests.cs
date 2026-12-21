using AMZN.Models.User;
using Xunit;

namespace AMZN.Tests.Unit.Account;

public class UserAvatarTests
{
    // Карточка и меню используют одинаковые инициалы, даже если заполнена только часть профиля.
    [Theory]
    [InlineData(" Jane ", "Smith", "seller@example.test", "JS")]
    [InlineData("олена", "коваль", null, "ОК")]
    [InlineData("Joe", null, null, "J")]
    [InlineData(null, "Kim", null, "K")]
    [InlineData(" ", null, "seller@example.test", "S")]
    [InlineData(null, null, "", "?")]
    public void Initials_UseNamesThenEmail(string? firstName, string? lastName, string? email, string expected)
    {
        var avatar = new UserAvatarModel(firstName, lastName, email);

        Assert.Equal(expected, avatar.Initials);
    }
}
