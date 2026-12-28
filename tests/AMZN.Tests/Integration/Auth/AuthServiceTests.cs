using System.Security.Cryptography;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Controllers.Admin;
using AMZN.Services.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Routing;
using AMZN.DTOs.Auth;
using AMZN.ErrorHandling;
using AMZN.Repositories.Users;
using AMZN.Security.Passwords;
using AMZN.Security.Tokens;
using AMZN.Services.Auth;
using AMZN.Shared.Transactions;
using AMZN.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AMZN.Tests.Integration.Auth;

public class AuthServiceTests
{
    private const string Email = "buyer@example.test";
    private const string Password = "Demo1234!";

    // Регистрация создаёт обычного пользователя, убирает лишние пробелы и приводит email к нижнему регистру.
    // Сверяем хеши пароля и refresh-токена в БД и проверяем, что сессия принадлежит новому пользователю.
    [LocalDbFact]
    public Task Register_NormalizesEmailAndStoresOnlyHashes()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            var result = await auth.RegisterAsync(Registration());
            var user = await db.Users.AsNoTracking().SingleAsync();
            Assert.Equal(UserRole.User, user.Role);
            Assert.Equal(Email, user.Email);
            Assert.Equal("Jane", user.FirstName);
            Assert.NotEqual(Password, user.PasswordHash);
            Assert.True(new PasswordHasher().VerifyPassword(Password, user.PasswordHash));
            var token = await db.UserRefreshTokens.AsNoTracking().SingleAsync();
            Assert.Equal(user.Id, token.UserId);
            Assert.Equal(Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(result.RefreshToken))), token.TokenHash);
            Assert.False(token.IsRevoked);
            Assert.True(token.ExpiresAt > DateTime.UtcNow);
            Assert.NotEmpty(result.AccessToken);
        });
    }

    // Повторная регистрация с тем же email в другом регистре должна вернуть 409,
    // не создавая второй аккаунт или дополнительную сессию.
    [LocalDbFact]
    public Task Register_DuplicateEmailReturnsConflictWithoutExtraSession()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            await auth.RegisterAsync(Registration());
            var duplicate = Registration();
            duplicate.Email = Email;
            var error = await Assert.ThrowsAsync<ApiException>(() => auth.RegisterAsync(duplicate));
            Assert.Equal(409, error.StatusCode);
            Assert.Equal(ErrorCodes.AuthEmailTaken, error.Code);
            Assert.Equal(1, await db.Users.CountAsync());
            Assert.Equal(1, await db.UserRefreshTokens.CountAsync());
        });
    }

    // Если выпуск JWT не удался, регистрация должна откатиться: в базе не остаётся ни аккаунта, ни сессии.
    [LocalDbFact]
    public Task Register_TokenFailureLeavesNoAccount()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db, missingKey: true);
            await Assert.ThrowsAsync<InvalidOperationException>(() => auth.RegisterAsync(Registration()));
            Assert.False(await db.Users.AnyAsync());
            Assert.False(await db.UserRefreshTokens.AnyAsync());
        });
    }

    // Неверный пароль и неизвестный email должны давать одинаковый код ошибки 401 без новой сессии.
    // Затем проверяем успешный вход с пробелами и другим регистром в email.
    [LocalDbFact]
    public Task Login_InvalidCredentialsHaveSameResponseAndCreateNoSession()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            await auth.RegisterAsync(Registration());
            foreach (string email in new[] { Email, "unknown@example.test" })
            {
                var error = await Assert.ThrowsAsync<ApiException>(() =>
                    auth.LoginAsync(new LoginRequestDto { Email = email, Password = "Wrong123!" }));
                Assert.Equal(401, error.StatusCode);
                Assert.Equal(ErrorCodes.AuthInvalidCredentials, error.Code);
            }
            Assert.Equal(1, await db.UserRefreshTokens.CountAsync());
            var login = await auth.LoginAsync(new LoginRequestDto { Email = " Buyer@example.test ", Password = Password });
            Assert.NotEmpty(login.AccessToken);
            Assert.Equal(2, await db.UserRefreshTokens.CountAsync());
        });
    }

    // Обновление выдаёт новую пару токенов и оставляет одну активную сессию.
    // Старый refresh-токен сразу отклоняется, а новый перестаёт работать после отзыва.
    [LocalDbFact]
    public Task Refresh_RotatesOnceAndRejectsRevokedTokens()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            var session = await auth.RegisterAsync(Registration());
            var original = new RefreshRequestDto { RefreshToken = session.RefreshToken };
            var next = await auth.RefreshAsync(original);
            Assert.NotEqual(session.RefreshToken, next.RefreshToken);
            Assert.NotEqual(session.AccessToken, next.AccessToken);
            await AssertInvalidAsync(auth, original.RefreshToken);
            Assert.Equal(1, await db.UserRefreshTokens.CountAsync(t => !t.IsRevoked));
            await auth.RevokeRefreshTokenAsync(next.RefreshToken);
            await AssertInvalidAsync(auth, next.RefreshToken);
            Assert.False(await db.UserRefreshTokens.AnyAsync(t => !t.IsRevoked));
        });
    }

    // Пустой, неизвестный и просроченный refresh-токены должны возвращать 401 без выдачи новой сессии.
    [LocalDbFact]
    public Task Refresh_RejectsEmptyUnknownAndExpiredTokens()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            var session = await auth.RegisterAsync(Registration());
            await db.UserRefreshTokens.ExecuteUpdateAsync(update =>
                update.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddDays(-1)));
            await AssertInvalidAsync(auth, " ");
            await AssertInvalidAsync(auth, "unknown");
            await AssertInvalidAsync(auth, session.RefreshToken);
            Assert.Equal(1, await db.UserRefreshTokens.CountAsync());
        });
    }

    // Если при обновлении не удалось выпустить JWT, отзыв прежнего refresh-токена должен откатиться.
    // Проверяем, что с тем же токеном можно повторить запрос.
    [LocalDbFact]
    public Task Refresh_TokenFailureKeepsPreviousSession()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            var session = await auth.RegisterAsync(Registration());
            var request = new RefreshRequestDto { RefreshToken = session.RefreshToken };
            await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService(db, missingKey: true).RefreshAsync(request));
            Assert.False(await db.UserRefreshTokens.AnyAsync(t => t.IsRevoked));
            Assert.NotEmpty((await auth.RefreshAsync(request)).AccessToken);
        });
    }

    // Две вкладки одновременно обновляют сессию одним refresh-токеном. Только один запрос должен
    // получить новую пару, второй — отказ 401. В базе остаётся одна активная сессия.
    [LocalDbFact]
    public Task Refresh_ConcurrentRequestsIssueOnlyOneNewSession()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var session = await CreateService(db).RegisterAsync(Registration());
            var options = new DbContextOptionsBuilder<DataContext>()
                .UseSqlServer(db.Database.GetConnectionString()).Options;
            async Task<bool> RefreshAsync()
            {
                await using var context = new DataContext(options);
                try
                {
                    await CreateService(context).RefreshAsync(new RefreshRequestDto { RefreshToken = session.RefreshToken });
                    return true;
                }
                catch (ApiException ex) when (ex.Code == ErrorCodes.AuthInvalidRefreshToken && ex.StatusCode == 401)
                {
                    return false;
                }
            }

            var results = await Task.WhenAll(RefreshAsync(), RefreshAsync());
            Assert.Single(results, success => success);
            Assert.Equal(2, await db.UserRefreshTokens.CountAsync());
            Assert.Equal(1, await db.UserRefreshTokens.CountAsync(t => !t.IsRevoked));
        });
    }

    // При входе по HTTPS MVC выдаёт две cookie с HttpOnly, Secure и SameSite=Lax.
    // Выход удаляет обе cookie и отзывает refresh-токен MVC, но отдельная сессия API продолжает работать.
    [LocalDbFact]
    public Task Mvc_LoginSetsProtectedCookiesAndLogoutRevokesOnlyThatSession()
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var auth = CreateService(db);
            var api = await auth.RegisterAsync(Registration());
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddControllersWithViews();
            using var provider = services.BuildServiceProvider();
            AdminController Controller()
            {
                var context = new DefaultHttpContext { RequestServices = provider };
                context.Request.Scheme = "https";
                return new AdminController(auth, NullLogger<AdminController>.Instance,
                    new AdminUserService(new UserRepository(db), new PasswordHasher()))
                {
                    ControllerContext = new ControllerContext { HttpContext = context, RouteData = new RouteData() },
                    TempData = new TempDataDictionary(context, provider.GetRequiredService<ITempDataProvider>())
                };
            }

            var login = Controller();
            Assert.IsType<OkResult>(await login.Login(new LoginRequestDto { Email = Email, Password = Password }));
            var cookies = login.Response.GetTypedHeaders().SetCookie;
            Assert.Equal(2, cookies.Count);
            Assert.All(cookies, cookie =>
            {
                Assert.True(cookie.HttpOnly);
                Assert.True(cookie.Secure);
                Assert.Equal(Microsoft.Net.Http.Headers.SameSiteMode.Lax, cookie.SameSite);
            });
            Assert.Contains(cookies, c => c.Name == "amzn_access");
            var refresh = cookies.Single(c => c.Name == "amzn_refresh").Value.ToString();
            var logout = Controller();
            logout.Request.Headers.Cookie = $"amzn_refresh={refresh}";
            await logout.Logout();
            var expired = logout.Response.GetTypedHeaders().SetCookie;
            Assert.Equal(2, expired.Count);
            Assert.All(expired, cookie => Assert.True(cookie.Expires < DateTimeOffset.UtcNow));
            await AssertInvalidAsync(auth, refresh);
            Assert.NotEmpty((await auth.RefreshAsync(new RefreshRequestDto { RefreshToken = api.RefreshToken })).AccessToken);
        });
    }

    // Без демоаккаунта вход по кнопке возвращает 401, даже если в БД есть другой пользователь.
    // После добавления записи с нужным ID токен получает именно этот аккаунт.
    [LocalDbFact]
    public Task DemoLogin_OnlyIssuesTokensForTheDedicatedAccount() => LocalDatabase.RunAsync(async db =>
    {
        var auth = CreateService(db);
        await auth.RegisterAsync(Registration());
        var error = await Assert.ThrowsAsync<ApiException>(() => auth.DemoLoginAsync());
        Assert.Equal(401, error.StatusCode);
        Assert.Equal(1, await db.UserRefreshTokens.CountAsync());

        var demo = new User
        {
            Id = Guid.Parse("48af888c-64f3-4149-a660-fa0cbea2577e"), Role = UserRole.Admin,
            Email = "changed@example.test", FirstName = "Demo", LastName = "User", PasswordHash = "unused"
        };
        db.Users.Add(demo);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var session = await auth.DemoLoginAsync();
        Assert.NotEmpty(session.AccessToken);
        Assert.True(await db.UserRefreshTokens.AnyAsync(t => t.UserId == demo.Id && !t.IsRevoked));
    });

    private static async Task AssertInvalidAsync(AuthService auth, string token)
    {
        var error = await Assert.ThrowsAsync<ApiException>(() =>
            auth.RefreshAsync(new RefreshRequestDto { RefreshToken = token }));
        Assert.Equal(401, error.StatusCode);
        Assert.Equal(ErrorCodes.AuthInvalidRefreshToken, error.Code);
    }

    private static RegisterRequestDto Registration()
    {
        return new RegisterRequestDto
        {
            FirstName = " Jane ", LastName = "Doe", Email = " Buyer@example.test ",
            Password = Password, PasswordRepeat = Password
        };
    }

    private static AuthService CreateService(DataContext db, bool missingKey = false)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        if (!missingKey)
            config["Jwt:Key"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        return new AuthService(new UserRepository(db), new UserRefreshTokenRepository(db),
            new PasswordHasher(), new JwtService(config), config, NullLogger<AuthService>.Instance,
            new EfTransactionManager(db));
    }
}
