using AMZN.Data.Entities;
using AMZN.DTOs.Auth;
using AMZN.ErrorHandling;
using AMZN.Repositories.Users;
using AMZN.Security.Passwords;
using AMZN.Security.Tokens;
using AMZN.Services.Auth;
using AMZN.Shared.Transactions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace AMZN.Tests.Unit.Auth;

public class LoginTests
{
    // Неизвестный email и неверный пароль дают одинаковую ошибку. В обоих случаях
    // нельзя выдавать токены или записывать новую сессию.
    [Theory]
    [InlineData(" Unknown@example.test ", "unknown@example.test", false)]
    [InlineData(" Buyer@example.test ", "buyer@example.test", true)]
    public async Task InvalidCredentials_ReturnUnauthorizedWithoutIssuingTokens(
        string email, string normalized, bool exists)
    {
        var users = new Mock<IUserRepository>(MockBehavior.Strict);
        var passwords = new Mock<IPasswordHasher>(MockBehavior.Strict);
        var sessions = new Mock<IUserRefreshTokenRepository>(MockBehavior.Strict);
        var jwt = new Mock<IJwtService>(MockBehavior.Strict);
        var user = exists ? new User { Email = normalized, PasswordHash = "test-hash" } : null;
        users.Setup(r => r.GetByEmailAsync(normalized)).ReturnsAsync(user);
        passwords.Setup(p => p.VerifyPassword("wrong", "test-hash")).Returns(false);
        var auth = new AuthService(users.Object, sessions.Object, passwords.Object, jwt.Object,
            new ConfigurationBuilder().Build(), NullLogger<AuthService>.Instance, Mock.Of<ITransactionManager>());

        var error = await Assert.ThrowsAsync<ApiException>(() =>
            auth.LoginAsync(new LoginRequestDto { Email = email, Password = "wrong" }));

        Assert.Equal(401, error.StatusCode);
        Assert.Equal(ErrorCodes.AuthInvalidCredentials, error.Code);
        users.Verify(r => r.GetByEmailAsync(normalized), Times.Once);
        passwords.Verify(p => p.VerifyPassword("wrong", "test-hash"), exists ? Times.Once() : Times.Never());
        jwt.VerifyNoOtherCalls();
        sessions.VerifyNoOtherCalls();
    }
}
