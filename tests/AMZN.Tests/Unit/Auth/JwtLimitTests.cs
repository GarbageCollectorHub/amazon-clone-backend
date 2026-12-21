using AMZN.Data.Entities;
using AMZN.Security.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace AMZN.Tests.Unit.Auth;

public class JwtLimitTests
{
    // Используем вымышленный ключ, на байт короче допустимого для HS256. Общая проверка
    // настроек должна отклонить его до выпуска токена и показать требуемую длину.
    [Fact]
    public void GenerateAccessToken_RejectsSigningKeyBelowMinimum()
    {
        var service = CreateService(31);

        var error = Assert.Throws<InvalidOperationException>(() => service.GenerateAccessToken(CreateUser()));

        Assert.Contains("at least 32 bytes", error.Message);
    }

    // Ключ ровно 32 байта должен работать. Без переопределения в конфигурации
    // access token по-прежнему действует 30 минут.
    [Fact]
    public void GenerateAccessToken_AcceptsMinimumKeyAndKeepsDefaultLifetime()
    {
        var service = CreateService(32);

        var (token, expiresInSeconds) = service.GenerateAccessToken(CreateUser());

        Assert.NotEmpty(token);
        Assert.Equal(30 * 60, expiresInSeconds);
    }

    // Имя и фамилия нужны только для отображения: пустое поле не должно мешать входу.
    [Theory]
    [InlineData("Олена", "Коваль")]
    [InlineData("Jane", " ")]
    [InlineData(null, null)]
    public void GenerateAccessToken_OnlyIncludesNonEmptyNames(string? firstName, string? lastName)
    {
        var user = CreateUser();
        user.FirstName = firstName!;
        user.LastName = lastName!;

        var (token, _) = CreateService(32).GenerateAccessToken(user);
        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);

        Assert.Equal(firstName, jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.GivenName)?.Value);
        Assert.Equal(string.IsNullOrWhiteSpace(lastName) ? null : lastName,
            jwt.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Surname)?.Value);
    }

    // Запрос мог пройти аутентификацию до истечения срока. Сохранение не должно оживить сессию.
    [Fact]
    public void UpdateNameClaims_ExpiredTokenIsNotReissued()
    {
        var user = CreateUser();
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(JwtRegisteredClaimNames.Exp, DateTimeOffset.UtcNow.AddSeconds(-5).ToUnixTimeSeconds().ToString())
        }, "Test");

        var token = CreateService(32).UpdateNameClaims(new ClaimsPrincipal(identity), "Jane", "Smith");

        Assert.Null(token);
    }

    private static JwtService CreateService(int keyBytes)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Key"] = Convert.ToBase64String(new byte[keyBytes]),
                ["Jwt:Issuer"] = "amzn-test",
                ["Jwt:Audience"] = "amzn-test"
            }).Build();
        return new JwtService(configuration);
    }

    private static User CreateUser() => new() { Id = Guid.NewGuid(), Email = "test@example.com" };
}
