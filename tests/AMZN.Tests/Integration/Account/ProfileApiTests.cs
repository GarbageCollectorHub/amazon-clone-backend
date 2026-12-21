using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AMZN.Controllers.Api;
using AMZN.Data.Entities;
using AMZN.ErrorHandling;
using AMZN.Middleware;
using AMZN.Repositories.Users;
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

    private static Dictionary<string, string?> ValidProfile() => new()
    {
        ["firstName"] = "Li", ["lastName"] = "Коваль",
        ["birthDate"] = null, ["phoneNumber"] = "+380501234567"
    };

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
                services.AddSingleton(Mock.Of<ITransactionManager>());
                services.AddSingleton<TimeProvider>(new TestClock());
                services.AddScoped<AccountService>();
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
