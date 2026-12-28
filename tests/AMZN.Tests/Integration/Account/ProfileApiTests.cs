using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AMZN.Controllers.Api;
using AMZN.Data.Entities;
using AMZN.ErrorHandling;
using AMZN.Middleware;
using AMZN.Repositories.Users;
using AMZN.Security.Passwords;
using AMZN.Services.Account;
using AMZN.Shared.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace AMZN.Tests.Integration.Account;

public class ProfileApiTests
{
    private const string ProfileUrl = "/api/account/profile";
    private readonly User _user = new()
    {
        Id = Guid.NewGuid(), FirstName = "Jane", LastName = "Smith",
        Email = "jane@example.test", PasswordHash = "stored-hash"
    };
    private readonly Mock<IUserRepository> _users = new();
    private readonly Mock<IUserRefreshTokenRepository> _tokens = new();

    // Без авторизации нельзя ни прочитать, ни изменить профиль.
    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task Profile_RequiresAuthentication(string method)
    {
        using var server = CreateServer(authenticated: false);
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), ProfileUrl);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // GET выбирает профиль по идентификатору из сессии и не возвращает хеш пароля.
    [Fact]
    public async Task GetProfile_ReturnsOnlyPublicAccountFields()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var json = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(ProfileUrl);
        Assert.Equal(_user.Id, json.GetProperty("id").GetGuid());
        Assert.Equal(_user.Email, json.GetProperty("email").GetString());
        Assert.False(json.TryGetProperty("passwordHash", out _));
    }

    // Токен может оставаться действительным после удаления пользователя.
    // При чтении и сохранении профиля API должен вернуть JSON с ошибкой 404.
    [Theory]
    [InlineData("GET")]
    [InlineData("PUT")]
    public async Task MissingAccount_ReturnsUserNotFound(string method)
    {
        using var server = CreateServer();
        _users.Setup(x => x.GetUserByIdAsync(_user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), ProfileUrl);
        if (method == "PUT")
            request.Content = JsonContent.Create(ValidProfile());

        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal(ErrorCodes.UserNotFound, error?.Code);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // Лишние поля в JSON отклоняем целиком, даже если остальные поля корректны.
    [Theory]
    [InlineData("role")]
    [InlineData("id")]
    [InlineData("email")]
    [InlineData("passwordHash")]
    public async Task UpdateProfile_RejectsUnexpectedFields(string field)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input[field] = "unexpected";
        using var response = await client.PutAsJsonAsync(ProfileUrl, input);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    // В PUT нельзя случайно стереть телефон или дату, забыв передать свойство.
    [Theory]
    [InlineData("phoneNumber")]
    [InlineData("birthDate")]
    public async Task UpdateProfile_RequiresExplicitOptionalFields(string field)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input.Remove(field);
        using var response = await client.PutAsJsonAsync(ProfileUrl, input);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    // До 18-летия и для будущих дат возвращаем ошибку поля BirthDate до обращения к БД.
    [Theory]
    [InlineData("2008-06-16")]
    [InlineData("2027-01-01")]
    public async Task UpdateProfile_InvalidAgeReturnsBirthDateError(string birthDate)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input["birthDate"] = birthDate;
        using var response = await client.PutAsJsonAsync(ProfileUrl, input);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal(ErrorCodes.ValidationError, error?.Code);
        var field = Assert.Single(error!.Errors!);
        Assert.Equal("BirthDate", field.Key);
        Assert.Equal("You must be at least 18 years old.", Assert.Single(field.Value));
        _users.VerifyNoOtherCalls();
    }

    // В день 18-летия, после него и без указанной даты рождения профиль можно сохранить.
    [Theory]
    [InlineData("2008-06-15")]
    [InlineData("2008-06-14")]
    [InlineData(null)]
    public async Task UpdateProfile_ValidAgeOrEmptyDateSavesChanges(string? birthDate)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input["birthDate"] = birthDate;
        using var response = await client.PutAsJsonAsync(ProfileUrl, input);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Li", _user.FirstName);
        Assert.Equal(birthDate, _user.BirthDate?.ToString("yyyy-MM-dd"));
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // Знак + не входит в лимит 15 цифр. Явный null очищает сохранённый номер.
    [Theory]
    [InlineData("+123456789012345")]
    [InlineData(null)]
    public async Task UpdateProfile_SavesInternationalNumberOrClearsIt(string? phoneNumber)
    {
        _user.PhoneNumber = "+380501234567";
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input["phoneNumber"] = phoneNumber;

        using var response = await client.PutAsJsonAsync(ProfileUrl, input);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(phoneNumber, _user.PhoneNumber);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // У профиля остался один маршрут записи: старый POST не должен изменять данные.
    [Fact]
    public async Task OldProfilePost_ReturnsNotFound()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/user/update", ValidProfile());
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    // Ошибки в имени и телефоне возвращаются до загрузки пользователя из БД.
    [Theory]
    [InlineData("firstName", "X")]
    [InlineData("lastName", "Test123")]
    [InlineData("phoneNumber", "not a phone")]
    [InlineData("phoneNumber", "380501234567")]
    [InlineData("phoneNumber", "+0501234567")]
    [InlineData("phoneNumber", "+1234567890123456")]
    public async Task UpdateProfile_RejectsInvalidInput(string field, string value)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var input = ValidProfile();
        input[field] = value;
        using var response = await client.PutAsJsonAsync(ProfileUrl, input);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    // При смене email через Bearer отзываем refresh-токены владельца,
    // но не отправляем браузеру команду удалить cookie другого аккаунта.
    [Fact]
    public async Task ChangeEmail_SavesNormalizedEmailWithoutClearingBrowserCookies()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test");
        _users.Setup(x => x.GetByIdForUpdateAsync(_user.Id)).ReturnsAsync(_user);
        _users.Setup(x => x.TryChangeEmailAsync(_user, "new@example.test", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        using var response = await client.PutAsJsonAsync("/api/account/email", new
        {
            currentPassword = "Current1234", newEmail = "New@Example.test"
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
        _users.Verify(x => x.TryChangeEmailAsync(_user, "new@example.test", It.IsAny<CancellationToken>()), Times.Once);
        _tokens.Verify(x => x.RevokeAllAsync(_user.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Занятый адрес даёт клиенту понятный код конфликта и не завершает сессии.
    [Fact]
    public async Task ChangeEmail_EmailTakenReturnsConflict()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        _users.Setup(x => x.GetByIdForUpdateAsync(_user.Id)).ReturnsAsync(_user);
        _users.Setup(x => x.TryChangeEmailAsync(_user, "used@example.test", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        using var response = await client.PutAsJsonAsync("/api/account/email", new
        {
            currentPassword = "Current1234", newEmail = "used@example.test"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AuthEmailTaken, (await response.Content.ReadFromJsonAsync<ApiErrorResponse>())?.Code);
        _tokens.VerifyNoOtherCalls();
    }

    // Через API сохраняется хеш нового пароля, а старые refresh-токены владельца отзываются.
    [Fact]
    public async Task ChangePassword_SavesHashAndRevokesSessions()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        _users.Setup(x => x.GetByIdForUpdateAsync(_user.Id)).ReturnsAsync(_user);

        using var response = await client.PutAsJsonAsync("/api/account/password", new
        {
            currentPassword = "Current1234", newPassword = "Another1234", confirmNewPassword = "Another1234"
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("updated-hash", _user.PasswordHash);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _tokens.Verify(x => x.RevokeAllAsync(_user.Id, It.IsAny<CancellationToken>()), Times.Once);
    }

    // Даже если в JSON указан чужой ID, проверяем пароль вошедшего пользователя.
    // Неверный пароль не должен менять данные или завершать сессии.
    [Theory]
    [InlineData("email")]
    [InlineData("password")]
    public async Task ChangeCredentials_ChecksPasswordForAuthenticatedUser(string path)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        _users.Setup(x => x.GetByIdForUpdateAsync(_user.Id)).ReturnsAsync(_user);
        using var response = await client.PutAsJsonAsync("/api/account/" + path, new
        {
            id = Guid.NewGuid(), currentPassword = "Wrong1234", newEmail = "new@example.test",
            newPassword = "Another1234", confirmNewPassword = "Another1234"
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.AuthInvalidCredentials, (await response.Content.ReadFromJsonAsync<ApiErrorResponse>())?.Code);
        _users.Verify(x => x.GetByIdForUpdateAsync(_user.Id), Times.Once);
        _users.VerifyNoOtherCalls();
        _tokens.VerifyNoOtherCalls();
    }

    // Неверный формат, слабый пароль и несовпадающее подтверждение отклоняются до обращения к БД.
    [Theory]
    [InlineData("email", "bad", "")]
    [InlineData("password", "short", "short")]
    [InlineData("password", "Another1234", "Different1234")]
    public async Task InvalidCredentialInput_ReturnsBadRequest(string path, string value, string confirm)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var response = await client.PutAsJsonAsync("/api/account/" + path, new
        {
            currentPassword = "Current1234", newEmail = value, newPassword = value, confirmNewPassword = confirm
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    // Авторизации недостаточно: без пароля запрос отклоняется ещё до чтения из БД.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task DeleteAccount_RequiresCurrentPassword(string? currentPassword)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var response = await client.PostAsJsonAsync("/api/user/delete", new { currentPassword });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        _users.VerifyNoOtherCalls();
    }

    private static Dictionary<string, string?> ValidProfile() => new()
    {
        ["firstName"] = "Li", ["lastName"] = "Коваль",
        ["birthDate"] = null, ["phoneNumber"] = "+380501234567"
    };

    // Запрос проходит через маршрутизацию, валидацию и обработчик ошибок API.
    // Пользователя задаём в тесте, поэтому настоящий JWT для этих запросов не нужен.
    private TestServer CreateServer(bool authenticated = true)
    {
        _users.Setup(x => x.GetUserByIdAsync(_user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_user);
        return new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddAuthentication("Bearer").AddJwtBearer();
                services.AddControllers().AddApplicationPart(typeof(AccountController).Assembly);
                services.AddApiValidationErrors();
                services.AddSingleton(_users.Object);
                services.AddSingleton(Mock.Of<IDeletedUserRepository>());
                var transactions = new Mock<ITransactionManager>();
                transactions.Setup(t => t.ExecuteAsync(It.IsAny<Func<Task<AccountChangeResult>>>()))
                    .Returns((Func<Task<AccountChangeResult>> action) => action());
                services.AddSingleton(transactions.Object);
                services.AddSingleton<TimeProvider>(new TestClock());
                services.AddScoped<AccountService>();
                services.AddSingleton(_tokens.Object);
                var hasher = new Mock<IPasswordHasher>();
                hasher.Setup(x => x.VerifyPassword("Current1234", "stored-hash")).Returns(true);
                hasher.Setup(x => x.HashPassword("Another1234")).Returns("updated-hash");
                services.AddSingleton(hasher.Object);
            })
            .Configure(app =>
            {
                app.UseMiddleware<ApiExceptionMiddleware>();
                app.UseRouting();
                app.UseAuthentication();
                if (authenticated)
                {
                    app.Use(async (context, next) =>
                    {
                        var id = new Claim(ClaimTypes.NameIdentifier, _user.Id.ToString());
                        context.User = new ClaimsPrincipal(new ClaimsIdentity([id], "Test"));
                        await next();
                    });
                }
                app.UseAuthorization();
                app.UseEndpoints(endpoints => endpoints.MapControllers());
            }));
    }

    private sealed class TestClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 15, 0, 0, 0, TimeSpan.Zero);
    }
}
