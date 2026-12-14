using System.Net;
using Xunit;

using AMZN.Tests.Infrastructure.Http;

namespace AMZN.Tests.Integration.RateLimiting;

public class CatalogWriteRateLimitTests
{
    // Создание и правка брендов, создание скидок и удаление категорий расходуют общий лимит.
    // Действия делят один лимит: следующая отправка любой из форм получает HTML 429.
    // Смена IP не сбрасывает лимит аккаунта, а другой аккаунт и формы загрузки имеют свои лимиты.
    [Fact]
    public async Task CatalogWrites_ShareAccountLimitButNotUploadLimit()
    {
        using var host = new RateLimitTestHost();
        const string brandPath = "/Admin/Brands/Create";
        const string editBrandPath = "/Admin/Brands/Edit/11111111-1111-1111-1111-111111111111";
        const string discountPath = "/Admin/Discounts/Create";
        const string firstAdmin = "11111111-1111-1111-1111-111111111111";
        const string secondAdmin = "22222222-2222-2222-2222-222222222222";

        const string deleteCategoryPath = RateLimitTestHost.CategoryDeletePath;

        await host.AssertAllowed(brandPath, 2, firstAdmin);
        await host.AssertAllowed(editBrandPath, 2, firstAdmin);
        await host.AssertAllowed(discountPath, 4, firstAdmin);
        await host.AssertAllowed(deleteCategoryPath, 2, firstAdmin);

        foreach (var path in new[] { brandPath, editBrandPath, discountPath, deleteCategoryPath })
        {
            using var response = await host.Post(path, firstAdmin, ip: "203.0.113.11");
            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
            Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
            Assert.NotNull(response.Headers.RetryAfter);
            Assert.Contains("too many catalog changes", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(10, host.AcceptedRequestCount);

        await host.AssertAllowed(brandPath, 1, secondAdmin);
        await host.AssertAllowed("/Admin/Products/Create", 10, firstAdmin);
        using var uploadRejected = await host.Post("/Admin/Products/Create", firstAdmin);
        Assert.Equal(HttpStatusCode.TooManyRequests, uploadRejected.StatusCode);
    }
}
