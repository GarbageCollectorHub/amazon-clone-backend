using System.Net;
using System.Security.Claims;
using AMZN.Controllers.Admin;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AMZN.Tests.Integration.Auth;

public class AdminAntiforgeryTests
{
    // Каждый POST в кабинете должен отклонять запрос без токена и пропускать запрос с токеном
    // и cookie от той же сессии. Действия контроллеров при этом не меняют данные.
    [Theory]
    [InlineData("/Admin/Login")]
    [InlineData("/Admin/DemoLogin")]
    [InlineData("/Admin/Logout")]
    [InlineData("/Admin/Profile/Edit")]
    [InlineData("/Admin/Profile/Email")]
    [InlineData("/Admin/Profile/Password")]
    [InlineData("/Admin/Register")]
    [InlineData("/Admin/Users/Create")]
    [InlineData("/Admin/Categories/Create")]
    [InlineData("/Admin/Categories/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("/Admin/Categories/Delete/11111111-1111-1111-1111-111111111111")]
    [InlineData("/Admin/Discounts/Create")]
    [InlineData("/Admin/Discounts/11111111-1111-1111-1111-111111111111/Edit")]
    [InlineData("/Admin/Discounts/11111111-1111-1111-1111-111111111111/End")]
    [InlineData("/Admin/Brands/Create")]
    [InlineData("/Admin/Brands/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("/Admin/Brands/Delete/11111111-1111-1111-1111-111111111111")]
    [InlineData("/Admin/Products/Create")]
    [InlineData("/Admin/Products/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("/Admin/Products/Delete/11111111-1111-1111-1111-111111111111")]
    public async Task AdminPost_RequiresAntiforgeryToken(string path)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var tokenResponse = await client.GetAsync("/test-antiforgery-token");
        tokenResponse.EnsureSuccessStatusCode();
        string cookie = tokenResponse.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        string token = await tokenResponse.Content.ReadAsStringAsync();

        using var missingToken = new HttpRequestMessage(HttpMethod.Post, path);
        missingToken.Headers.Add("Cookie", cookie);
        using var rejected = await client.SendAsync(missingToken);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        using var validToken = new HttpRequestMessage(HttpMethod.Post, path);
        validToken.Headers.Add("Cookie", cookie);
        validToken.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });
        using var accepted = await client.SendAsync(validToken);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
    }

    // Страница кабинета открывается без токена. POST к REST API не требует токен от MVC-формы.
    [Theory]
    [InlineData("GET", "/Admin/Products/Create")]
    [InlineData("GET", "/Admin/Profile")]
    [InlineData("GET", "/Admin/Discounts")]
    [InlineData("GET", "/Admin/Users/Create")]
    [InlineData("POST", "/api/auth/login")]
    public async Task AdminGetAndApiPost_DoNotRequireMvcAntiforgeryToken(string method, string path)
    {
        using var server = CreateServer();
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // Обычный продавец не может открывать административные страницы или отправлять их формы.
    // Тест проверяет ограничения на сервере, не полагаясь на скрытые ссылки в боковом меню.
    [Theory]
    [InlineData("GET", "/Admin/Brands")]
    [InlineData("GET", "/Admin/Brands/Create")]
    [InlineData("GET", "/Admin/Brands/Products/11111111-1111-1111-1111-111111111111")]
    [InlineData("POST", "/Admin/Brands/Create")]
    [InlineData("POST", "/Admin/Brands/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("POST", "/Admin/Brands/Delete/11111111-1111-1111-1111-111111111111")]
    [InlineData("GET", "/Admin/Categories")]
    [InlineData("GET", "/Admin/Categories/Create")]
    [InlineData("GET", "/Admin/Categories/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("POST", "/Admin/Categories/Create")]
    [InlineData("POST", "/Admin/Categories/Edit/11111111-1111-1111-1111-111111111111")]
    [InlineData("POST", "/Admin/Categories/Delete/11111111-1111-1111-1111-111111111111")]
    [InlineData("GET", "/Admin/Users/Create")]
    [InlineData("POST", "/Admin/Users/Create")]
    public async Task AdminPages_RequireAdminRole(string method, string path)
    {
        using var server = CreateServer(role: "User");
        using var client = server.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static TestServer CreateServer(string role = "Admin")
    {
        return new TestServer(new WebHostBuilder()
            .ConfigureServices(services =>
            {
                services.AddAuthentication("TestCookie").AddCookie("TestCookie", options =>
                {
                    options.Events.OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    };
                });
                services.AddAuthorization();
                services.AddDataProtection().UseEphemeralDataProtectionProvider();
                services.AddControllersWithViews(options => options.Filters.Add(new StopBeforeActionFilter()))
                    .AddApplicationPart(typeof(AdminController).Assembly);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.Use(async (context, next) =>
                {
                    // Роль задаёт сам тест. Здесь нет регистрации, JWT или обращения к базе.
                    var claims = new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "test-user"),
                        new Claim(ClaimTypes.Role, role)
                    };
                    context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
                    await next();
                });
                app.UseAuthorization();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/test-antiforgery-token", async context =>
                    {
                        var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
                        var tokens = antiforgery.GetAndStoreTokens(context);
                        await context.Response.WriteAsync(tokens.RequestToken!);
                    });
                    endpoints.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
                });
            }));
    }

    // Фильтр отвечает 204 только после проверок MVC, но до запуска действий и обращения к БД.
    private sealed class StopBeforeActionFilter : IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            context.Result = new NoContentResult();
        }

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }
    }
}
