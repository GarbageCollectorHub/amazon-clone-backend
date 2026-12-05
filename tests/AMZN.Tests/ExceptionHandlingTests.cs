using System.Net;
using System.Text.Json;
using AMZN.Controllers;
using AMZN.DTOs.Common;
using AMZN.Extensions;
using AMZN.Shared.Exceptions;
using AMZN.Shared.Exceptions.Errors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AMZN.Tests;

public class ExceptionHandlingTests
{
    private const string InternalExceptionDetails = "Simulated failure with details meant for logs only.";

    // В Production ожидаемая ошибка сохраняет свой статус и код, а неожиданный сбой
    // возвращает общий JSON-ответ 500. В обоих случаях вместо JSON не должна прийти HTML-страница MVC.
    [Theory]
    [InlineData("/api/test/not-found", HttpStatusCode.NotFound, ErrorCodes.ProductNotFound, "Product not found")]
    [InlineData("/api/test/failure", HttpStatusCode.InternalServerError, ErrorCodes.InternalError, "Internal server error")]
    public async Task ProductionApi_WhenEndpointThrows_ReturnsJsonWithExpectedStatus(
        string path, HttpStatusCode expectedStatus, string expectedCode, string publicMessage)
    {
        await using var app = await StartProductionAppAsync();
        using var client = app.GetTestClient();
        using var response = await client.GetAsync(path);

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        string json = await response.Content.ReadAsStringAsync();
        var error = JsonSerializer.Deserialize<ApiErrorResponse>(json, JsonSerializerOptions.Web);
        Assert.NotNull(error);
        Assert.Equal(expectedCode, error.Code);
        Assert.Equal(publicMessage, error.Message);
        Assert.False(string.IsNullOrWhiteSpace(error.TraceId));
        Assert.DoesNotContain(InternalExceptionDetails, json);
    }

    // При сбое на странице или при отправке формы браузер получает реальную страницу
    // /Home/Error со статусом 500. Пользователь видит ID запроса, но не детали исключения.
    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task ProductionMvc_WhenEndpointThrows_RendersErrorPage(string method)
    {
        await using var app = await StartProductionAppAsync();
        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/Admin/test/failure");
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);

        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains("An error occurred while processing your request.", html);
        Assert.Contains("Request ID:", html);
        Assert.DoesNotContain(InternalExceptionDetails, html);
    }

    private static async Task<WebApplication> StartProductionAppAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(HomeController).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

        var app = builder.Build();
        // Тот же метод, что в Program.cs. Тестовые маршруты вызывают ошибки без БД и Azure.
        app.UseAmznExceptionHandling();
        app.UseRouting();
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        app.MapGet("/api/test/not-found", ThrowProductNotFound);
        app.MapGet("/api/test/failure", ThrowUnexpectedException);
        app.MapMethods("/Admin/test/failure", [HttpMethods.Get, HttpMethods.Post], ThrowUnexpectedException);
        await app.StartAsync();
        return app;
    }

    private static IResult ThrowProductNotFound()
    {
        throw new ApiException(ErrorCodes.ProductNotFound, "Product not found", StatusCodes.Status404NotFound);
    }

    private static IResult ThrowUnexpectedException()
    {
        throw new InvalidOperationException(InternalExceptionDetails);
    }
}
