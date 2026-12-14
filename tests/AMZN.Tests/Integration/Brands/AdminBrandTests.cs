using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using AMZN.Controllers.Admin;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Repositories.Brands;
using AMZN.Services.BrandService;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

using AMZN.Tests.Infrastructure;

namespace AMZN.Tests.Integration.Brands;

public class AdminBrandTests
{
    private const string Path = "/Admin/Brands";

    // Список товаров бренда разбит на страницы. Проверяем, что на них нет повторов и товаров другого бренда.
    [LocalDbFact]
    public Task Products_ReturnOnlySelectedBrandAcrossPages()
    {
        return WithCatalogAsync(async (db, client, id) =>
        {
            var sample = await db.Products.FirstAsync();
            db.Products.Add(new Product
            {
                Title = "Another tablet", Brand = new Brand { Name = "Sony" },
                SellerId = sample.SellerId, CategoryId = sample.CategoryId,
                Price = 10, PrimaryImageUrl = "/other.png"
            });
            await db.SaveChangesAsync();
            string first = await client.GetStringAsync($"{Path}/Products/{id}");
            Assert.DoesNotContain("Another tablet", first);
            Assert.Contains("Tablet 10", first);
            Assert.DoesNotContain("Tablet 11", first);
            string second = await client.GetStringAsync($"{Path}/Products/{id}?page=2");
            Assert.Contains("Tablet 11", second);
            Assert.DoesNotContain("Tablet 10", second);
        });
    }

    // Поиск и фильтр по наличию товаров применяются до разбивки на страницы. При обратной сортировке
    // на второй странице должен остаться первый по алфавиту бренд, а несовместимые фильтры дают пустой список.
    [LocalDbFact]
    public Task Index_AppliesSearchUsageAndSortBeforePaging()
    {
        return WithCatalogAsync(async (_, client, _) =>
        {
            string used = await client.GetStringAsync(Path + "?usage=Used&search=ppl");
            Assert.Contains("Apple", used);
            Assert.DoesNotContain("Unused 01", used);
            string unused = await client.GetStringAsync(Path + "?usage=Unused&descending=true&page=2");
            Assert.Contains("Unused 01", unused);
            Assert.DoesNotContain("Unused 02", unused);
            Assert.DoesNotContain("Apple", unused);
            Assert.Contains("No brands found", await client.GetStringAsync(Path + "?usage=Unused&search=ppl"));
        });
    }

    // Бренд с товарами удалить нельзя. После удаления последнего свободного бренда на второй странице
    // должна открыться первая страница с тем же фильтром.
    [LocalDbFact]
    public Task Delete_BlocksUsedBrandAndReturnsToLastAvailablePage()
    {
        return WithCatalogAsync(async (db, client, id) =>
        {
            using var blocked = await PostAsync(client, $"Delete/{id}");
            Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);
            Assert.True(await db.Brands.AnyAsync(b => b.Id == id));
            var last = await db.Brands.SingleAsync(b => b.Name == "Unused 11");
            using var deleted = await PostAsync(client, $"Delete/{last.Id}?usage=Unused&page=2");
            Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
            Assert.False(await db.Brands.AnyAsync(b => b.Id == last.Id));
            string html = await client.GetStringAsync(deleted.Headers.Location);
            Assert.Contains("1–10 of 10 brands", html);
            Assert.DoesNotContain("Apple", html);
        });
    }

    // Занятое имя оставляет окно редактирования открытым и не меняет бренд. Своё имя можно сохранить
    // повторно, а после переименования все товары должны остаться у того же бренда.
    [LocalDbFact]
    public Task Edit_RejectsDuplicateButAllowsOwnNameAndKeepsProducts()
    {
        return WithCatalogAsync(async (db, client, id) =>
        {
            using var created = await PostAsync(client, "Create", " Sony ");
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
            Assert.True(await db.Brands.AnyAsync(b => b.Name == "Sony"));
            using var duplicate = await PostAsync(client, $"Edit/{id}", "Sony");
            string invalid = await duplicate.Content.ReadAsStringAsync();
            Assert.Contains("already exists", invalid);
            Assert.Contains("data-open=\"True\"", invalid);
            Assert.Contains("Edit brand", invalid);
            Assert.True(await db.Brands.AnyAsync(b => b.Id == id && b.Name == "Apple"));
            using var unchanged = await PostAsync(client, $"Edit/{id}", "Apple");
            Assert.Equal(HttpStatusCode.Redirect, unchanged.StatusCode);
            using var renamed = await PostAsync(client, $"Edit/{id}", "Apple Inc");
            Assert.Equal(HttpStatusCode.Redirect, renamed.StatusCode);
            Assert.Equal(11, await db.Products.CountAsync(p => p.BrandId == id && p.Brand.Name == "Apple Inc"));
        });
    }

    // Пробелы, дубликат с пробелами по краям и имя длиннее 64 символов не должны создавать бренд.
    // Проверяем отдельно, что имя ровно из 64 символов допустимо.
    [LocalDbFact]
    public Task Create_RejectsInvalidNamesWithoutWritingAndAcceptsMaxLength()
    {
        return WithCatalogAsync(async (db, client, _) =>
        {
            foreach (string name in new[] { "   ", new string('x', 65), " Apple " })
            {
                using var response = await PostAsync(client, "Create", name);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Contains("data-open=\"True\"", await response.Content.ReadAsStringAsync());
            }
            Assert.Equal(12, await db.Brands.CountAsync());
            using var valid = await PostAsync(client, "Create", new string('x', 64));
            Assert.Equal(HttpStatusCode.Redirect, valid.StatusCode);
            Assert.Equal(13, await db.Brands.CountAsync());
        });
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string action, string name = "")
    {
        return client.PostAsync($"{Path}/{action}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = name
        }));
    }

    private static async Task WithCatalogAsync(Func<DataContext, HttpClient, Guid, Task> test)
    {
        await LocalDatabase.RunAsync(async db =>
        {
            var brand = new Brand { Name = "Apple" };
            var seller = new User { FirstName = "Demo", LastName = "Seller", Email = "seller@example.test", PasswordHash = "unused" };
            var category = new Category { Name = "Tablets", Description = "", ImageUrl = "/tablet.png" };
            for (int i = 1; i <= 11; i++)
            {
                db.Products.Add(new Product { Brand = brand, Seller = seller, Category = category,
                    Title = $"Tablet {i:D2}", PrimaryImageUrl = "/tablet.png", Price = 25 });
                db.Brands.Add(new Brand { Name = $"Unused {i:D2}" });
            }
            await db.SaveChangesAsync();
            await using var app = await StartAsync(db);
            using var client = app.GetTestClient();
            using var response = await client.GetAsync(Path);
            response.EnsureSuccessStatusCode();
            string html = await response.Content.ReadAsStringAsync();
            Assert.Contains("1–10 of 12 brands", html);
            string cookie = response.Headers.GetValues("Set-Cookie").First().Split(';')[0];
            string token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]+value=\"([^\"]+)\"").Groups[1].Value;
            Assert.NotEmpty(token);
            client.DefaultRequestHeaders.Add("Cookie", cookie);

            client.DefaultRequestHeaders.Add("RequestVerificationToken", token);
            await test(db, client, brand.Id);
        });
    }

    private static async Task<WebApplication> StartAsync(DataContext db)
    {
        string? connection = db.Database.GetConnectionString();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AdminBrandsController).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication("TestCookie").AddCookie("TestCookie");
        builder.Services.AddAuthorization();
        builder.Services.AddDbContext<DataContext>(options => options.UseSqlServer(connection));
        builder.Services.AddScoped<IBrandRepository, BrandRepository>();
        builder.Services.AddScoped<BrandService>();

        var app = builder.Build();
        app.UseRouting();
        app.Use(async (context, next) =>
        {
            // Изолируем проверку формы от входа и выдачи JWT. Авторизация MVC остаётся включённой.
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")], "Test"));
            await next();
        });
        app.UseAuthorization();
        app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
        await app.StartAsync();
        return app;
    }
}
