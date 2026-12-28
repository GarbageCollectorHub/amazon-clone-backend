using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using AMZN.Controllers.Admin;
using AMZN.Data.Entities;
using AMZN.Repositories.Users;
using AMZN.Security.Tokens;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Configuration;
using AMZN.Services.Account;
using AMZN.Shared.Transactions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace AMZN.Tests.Integration.Account;

public class AdminProfileTests
{
    private const string Url = "/Admin/Profile";
    private readonly long _expiry = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
    private readonly Mock<IUserRepository> _users = new();
    private readonly User _seller = new()
    {
        Id = Guid.NewGuid(), Email = "seller@example.test", FirstName = "Jane", LastName = "Smith",
        PhoneNumber = "+380501234567", BirthDate = new DateOnly(1994, 5, 15)
    };

    // Смена имени обновляет только access cookie. Срок, ID, роль и email берём из сессии, не из формы.
    [Fact]
    public async Task Edit_OnlyChangesOwnProfileFields()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        form["Form.Id"] = Guid.NewGuid().ToString();
        form["Form.Role"] = "Admin";
        form["Form.Email"] = "other@example.test";

        using var response = await client.PostAsync(Url + "/Edit", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(Url, response.Headers.Location?.OriginalString);
        var cookies = response.Headers.GetValues("Set-Cookie");
        Assert.DoesNotContain(cookies, value => value.StartsWith("amzn_refresh="));
        string access = Assert.Single(cookies, value => value.StartsWith("amzn_access="));
        Assert.Contains("httponly", access.ToLowerInvariant());
        var token = new JwtSecurityTokenHandler().ReadJwtToken(access.Split(';')[0]["amzn_access=".Length..]);
        Assert.Equal(_expiry, token.Payload.Expiration);
        Assert.Equal(_seller.Id.ToString(), token.Subject);
        Assert.Equal("seller@example.test", token.Payload[ClaimTypes.Email]);
        Assert.Equal("User", token.Payload[ClaimTypes.Role]);
        Assert.Equal("Alex", token.Payload[ClaimTypes.GivenName]);
        Assert.Equal("Smith", token.Payload[ClaimTypes.Surname]);
        Assert.Equal("Alex", _seller.FirstName);
        Assert.Equal("seller@example.test", _seller.Email);
        Assert.Equal(UserRole.User, _seller.Role);
        Assert.Null(_seller.PhoneNumber);
        Assert.Null(_seller.BirthDate);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // Очистка телефона и даты рождения не меняет имя в меню, поэтому не требует нового JWT.
    [Fact]
    public async Task Edit_UnchangedNameKeepsAccessCookie()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        form["Form.FirstName"] = "Jane";

        using var response = await client.PostAsync(Url + "/Edit", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(_seller.PhoneNumber);
        AssertNoAuthCookies(response);
    }

    // При явной авторизации через заголовок MVC не должен подменять сессию из cookie.
    [Fact]
    public async Task Edit_BearerRequestDoesNotWriteAuthCookies()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        client.DefaultRequestHeaders.Authorization = new("Bearer", "test");

        using var response = await client.PostAsync(Url + "/Edit", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("Alex", _seller.FirstName);
        AssertNoAuthCookies(response);
    }

    // Старый JWT не содержит имени. Меню остаётся доступным и показывает первую букву email.
    [Fact]
    public async Task Index_LegacyTokenShowsEmailInitialAndProfileLink()
    {
        using var server = CreateServer(withNames: false);
        using var client = server.CreateClient();
        string html = await client.GetStringAsync(Url);

        Assert.Contains("class=\"user-menu-name\">My account</span>", html);
        Assert.Contains("<span>S</span>", html);
        Assert.Contains("href=\"/Admin/Profile\"", html);
        Assert.Contains("action=\"/Admin/Logout\"", html);
        Assert.Contains("<span>JS</span>", html);
    }

    // В шапке показываем имя из JWT, не раскрывая email до открытия меню.
    [Fact]
    public async Task Index_ProfileButtonShowsNameAndInitials()
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        string html = await client.GetStringAsync(Url);

        string button = Regex.Match(html, """<button class="topbar-button user-menu-toggle"[^>]*>(.*?)</button>""",
            RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("Jane Smith", button);
        Assert.Contains("<span>JS</span>", button);
        Assert.DoesNotContain(_seller.Email, button);
    }

    // После ошибки MVC открывает редактор с введённым именем, но карточка показывает сохранённое.
    // Отсутствие поля в запросе не должно приводить к удалению телефона или даты рождения.
    [Theory]
    [InlineData("BirthDate", "2099-01-01")]
    [InlineData("PhoneNumber", "123")]
    [InlineData("LastName", "Smith123")]
    [InlineData("PhoneNumber", null)]
    [InlineData("BirthDate", null)]
    public async Task Edit_InvalidFormReopensEditorWithoutSaving(string field, string? value)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        if (value is null)
            form.Remove("Form." + field);
        else
            form["Form." + field] = value;

        using var response = await client.PostAsync(Url + "/Edit", new FormUrlEncodedContent(form));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("data-open=\"True\"", html);
        Assert.Contains("value=\"Alex\"", html);
        Assert.Contains("Jane Smith", html);
        Assert.Contains("field-validation-error", html);
        AssertNoAuthCookies(response);
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // Если аккаунт удалён до загрузки страницы или во время правки, старые cookie больше не нужны.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingUser_ExpiresCookiesAndReturnsUnauthorized(bool editing)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = editing ? await OpenProfileAsync(client) : null;
        _users.Setup(x => x.GetUserByIdAsync(_seller.Id, It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        using var response = editing
            ? await client.PostAsync(Url + "/Edit", new FormUrlEncodedContent(form!))
            : await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie");
        Assert.Contains(cookies, cookie => cookie.StartsWith("amzn_access=;"));
        Assert.Contains(cookies, cookie => cookie.StartsWith("amzn_refresh=;"));
        _users.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // При неверном email или слишком коротком пароле открывается только отправленная
    // форма. Введённый текущий пароль не должен попасть в HTML ответа.
    [Theory]
    [InlineData("Password", "Password.NewPassword", "short")]
    [InlineData("Email", "Email.NewEmail", "invalid")]
    public async Task InvalidCredentials_ReopenOnlySubmittedDialog(string editor, string field, string value)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        form[editor + ".CurrentPassword"] = "NeverEcho123";
        form[field] = value;
        using var response = await client.PostAsync(Url + "/" + editor, new FormUrlEncodedContent(form));
        string html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(Regex.Matches(html, "data-open=\"True\""));
        Assert.Matches("id=\"change" + editor + "\"[^>]*data-open=\"True\"", html);
        Assert.DoesNotContain("NeverEcho123", html);
        AssertNoAuthCookies(response);
    }

    // Текущий пароль есть в обеих формах. Ошибка сервиса должна попасть только в отправленную форму.
    [Theory]
    [InlineData("Password")]
    [InlineData("Email")]
    public async Task WrongCurrentPassword_ShowsErrorInSubmittedDialog(string editor)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        form[editor + ".CurrentPassword"] = "Wrong1234";
        form["Email.NewEmail"] = "new@example.test";
        form["Password.NewPassword"] = form["Password.ConfirmNewPassword"] = "Another1234";

        using var response = await client.PostAsync(Url + "/" + editor, new FormUrlEncodedContent(form));
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(Regex.Matches(html, "data-open=\"True\""));
        Assert.Matches("id=\"change" + editor + "\"[^>]*data-open=\"True\"", html);
        Assert.Contains("Current password is incorrect.", html);
        Assert.DoesNotContain("Wrong1234", html);
        AssertNoAuthCookies(response);
    }

    // После успешной смены данных входа браузер удаляет обе cookie и возвращается на страницу входа.
    [Theory]
    [InlineData("Password")]
    [InlineData("Email")]
    public async Task ChangeCredentials_SignsOut(string editor)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        var form = await OpenProfileAsync(client);
        form[editor + ".CurrentPassword"] = "Current1234";
        form["Email.NewEmail"] = "new@example.test";
        form["Password.NewPassword"] = form["Password.ConfirmNewPassword"] = "Another1234";
        using var response = await client.PostAsync(Url + "/" + editor, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        var cookies = response.Headers.GetValues("Set-Cookie");
        Assert.Contains(cookies, value => value.StartsWith("amzn_access=;"));
        Assert.Contains(cookies, value => value.StartsWith("amzn_refresh=;"));
        if (editor == "Email")
            _users.Verify(x => x.TryChangeEmailAsync(_seller, "new@example.test", It.IsAny<CancellationToken>()), Times.Once);
        else
            Assert.Equal("updated-hash", _seller.PasswordHash);
    }

    // Для POST нужны оба значения с одной страницы: скрытое поле формы и antiforgery-cookie.
    private static async Task<Dictionary<string, string>> OpenProfileAsync(HttpClient client)
    {
        using var response = await client.GetAsync(Url);
        response.EnsureSuccessStatusCode();
        string html = await response.Content.ReadAsStringAsync();
        string token = Regex.Match(html, """name="__RequestVerificationToken"[^>]*value="([^"]+)""").Groups[1].Value;
        Assert.NotEmpty(token);
        client.DefaultRequestHeaders.Add("Cookie", response.Headers.GetValues("Set-Cookie").First().Split(';')[0]);
        return new()
        {
            ["__RequestVerificationToken"] = token,
            ["Form.FirstName"] = "Alex", ["Form.LastName"] = "Smith",
            ["Form.BirthDate"] = "", ["Form.PhoneNumber"] = ""
        };
    }

    private static void AssertNoAuthCookies(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
            Assert.DoesNotContain(cookies, c => c.StartsWith("amzn_access=") || c.StartsWith("amzn_refresh="));
    }

    private TestServer CreateServer(bool withNames = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Convert.ToBase64String(new byte[32]),
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test"
        }).Build();
        var identity = new ClaimsIdentity("Test");
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, _seller.Id.ToString()));
        identity.AddClaim(new Claim(ClaimTypes.Email, _seller.Email));
        identity.AddClaim(new Claim(ClaimTypes.Role, _seller.Role.ToString()));
        identity.AddClaim(new Claim(JwtRegisteredClaimNames.Exp, _expiry.ToString()));
        if (withNames)
        {
            identity.AddClaim(new Claim(ClaimTypes.GivenName, _seller.FirstName));
            identity.AddClaim(new Claim(ClaimTypes.Surname, _seller.LastName));
        }
        _users.Setup(x => x.GetUserByIdAsync(_seller.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_seller);
        return new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddAuthorization();
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddControllersWithViews().AddApplicationPart(typeof(AdminProfileController).Assembly);
                services.AddSingleton(_users.Object);
                services.AddSingleton(Mock.Of<IDeletedUserRepository>());
                var transactions = new Mock<ITransactionManager>();
                transactions.Setup(t => t.ExecuteAsync(It.IsAny<Func<Task<AccountChangeResult>>>()))
                    .Returns((Func<Task<AccountChangeResult>> action) => action());
                services.AddSingleton(transactions.Object);
                services.AddScoped<AccountService>();
                services.AddSingleton(Mock.Of<IUserRefreshTokenRepository>());
                _users.Setup(x => x.GetByIdForUpdateAsync(_seller.Id)).ReturnsAsync(_seller);
                _users.Setup(x => x.TryChangeEmailAsync(_seller, "new@example.test", It.IsAny<CancellationToken>())).ReturnsAsync(true);
                var hasher = new Mock<AMZN.Security.Passwords.IPasswordHasher>();
                hasher.Setup(x => x.VerifyPassword("Current1234", It.IsAny<string>())).Returns(true);
                hasher.Setup(x => x.HashPassword("Another1234")).Returns("updated-hash");
                services.AddSingleton(hasher.Object);
                services.AddSingleton<IJwtService>(new JwtService(config));
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.Use(async (context, next) =>
                {
                    context.User = new ClaimsPrincipal(identity);
                    await next();
                });
                app.UseAuthorization();
                app.UseEndpoints(routes => routes.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}"));
            }));
    }
}
