using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.RegularExpressions;
using AMZN.Controllers.Admin;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Models.Category;
using AMZN.Repositories.Admin;
using AMZN.Services.Admin;
using AMZN.Services.Storage.Cloud;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

using AMZN.Tests.Infrastructure;

namespace AMZN.Tests.Integration.Categories;

public class AdminCategoryTests
{
    // Родитель идёт перед потомками, а счётчик включает товары на всех уровнях ветки.
    // Строки содержат URL обложки из базы или пустое значение для категории без картинки.
    // Категория, у которой есть только привязка к акции, тоже не должна быть доступна для удаления.
    [LocalDbFact]
    public Task Tree_ShowsProductsAcrossTheBranchAndWhyDeletionIsBlocked()
    {
        return WithCatalogAsync(async (_, service, _, catalog) =>
        {
            var rows = await service.GetTreeAsync(default);

            Assert.Equal(new[] { "Accessories", "Electronics", "Laptops", "Gaming laptops", "Tablets" },
                rows.Select(row => row.Name));
            Assert.Equal(new[] { 0, 2, 1, 1, 0 }, rows.Select(row => row.ProductCount));
            Assert.Equal(catalog.Electronics.ImageUrl, rows[1].ImageUrl);
            Assert.Equal("", rows[4].ImageUrl);
            Assert.Equal(catalog.Laptops.Id, rows[3].ParentId);
            Assert.Equal(new[] { true, false }, rows[3].BranchLines);
            Assert.Contains("discount", rows[0].DeleteBlockReason);
            Assert.Contains("subcategories", rows[1].DeleteBlockReason);
            Assert.Contains("products", rows[3].DeleteBlockReason);
            Assert.Null(rows[4].DeleteBlockReason);
        });
    }

    // Новая категория получает свою обложку, а обычное редактирование не загружает файл повторно.
    // Проверяем сохранённые значения из базы, а не только данные в форме или в EF-трекере.
    [LocalDbFact]
    public Task Save_CreatesChildAndKeepsCoverUnlessItIsReplaced()
    {
        return WithCatalogAsync(async (db, service, storage, catalog) =>
        {
            var form = new CategoryCreateFormModel
            {
                Name = "    Keyboards    ", Description = "Mechanical and wireless keyboards",
                ParentId = catalog.Accessories.Id, Image = TestImages.Create()
            };
            CategorySaveResult createdResult = await service.SaveAsync(null, form, default);
            Assert.True(createdResult.Succeeded);
            var created = await db.Categories.AsNoTracking().SingleAsync(category => category.Name == "Keyboards");
            Assert.Equal(catalog.Accessories.Id, created.ParentId);
            Assert.Equal("/images/cover-1.jpg", created.ImageUrl);

            var edit = new CategoryFormModel { Name = "Wireless keyboards", Description = form.Description };
            CategorySaveResult editedResult = await service.SaveAsync(created.Id, edit, default);
            Assert.True(editedResult.Succeeded);
            var updated = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == created.Id);
            Assert.Equal("Wireless keyboards", updated.Name);
            Assert.Null(updated.ParentId);
            Assert.Equal(created.ImageUrl, updated.ImageUrl);
            Assert.Equal(1, storage.UploadCount);

            edit.Image = TestImages.Create();
            CategorySaveResult replacedCoverResult = await service.SaveAsync(created.Id, edit, default);
            Assert.True(replacedCoverResult.Succeeded);
            Assert.Equal(2, storage.UploadCount);
            Assert.Equal("/images/cover-2.jpg",
                await db.Categories.Where(category => category.Id == created.Id).Select(category => category.ImageUrl).SingleAsync());
        });
    }

    // В списке родителей нет самой категории и её потомков. Даже если форма всё же передаст
    // один из этих ID, сервер вернёт ошибку и не изменит дерево или имя категории.
    [LocalDbFact]
    public Task Edit_RejectsCyclesAndDuplicateNames()
    {
        return WithCatalogAsync(async (db, service, storage, catalog) =>
        {
            var editor = Assert.IsType<CategoryEditorViewModel>(await service.GetEditorAsync(catalog.Electronics.Id, default));
            Assert.Equal("Accessories", Assert.Single(editor.Parents).Name);

            var form = new CategoryFormModel
            {
                Name = "Accessories", Description = "Electronics and computers",
                ParentId = catalog.Gaming.Id, Image = TestImages.Create()
            };
            CategorySaveResult result = await service.SaveAsync(catalog.Electronics.Id, form, default);
            Assert.Contains(nameof(CategoryFormModel.ParentId), result.FieldErrors.Keys);
            Assert.Contains(nameof(CategoryFormModel.Name), result.FieldErrors.Keys);
            Assert.Equal(0, storage.UploadCount);

            form.Name = "Computers";
            form.ParentId = catalog.Electronics.Id;
            CategorySaveResult selfParent = await service.SaveAsync(catalog.Electronics.Id, form, default);
            Assert.Contains(nameof(CategoryFormModel.ParentId), selfParent.FieldErrors.Keys);
            var saved = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == catalog.Electronics.Id);
            Assert.Equal("Electronics", saved.Name);
            Assert.Null(saved.ParentId);
        });
    }

    // Две отдельные сессии пытаются назначить категории родителями друг друга.
    // Даже если обе формы открыли до первого сохранения, в базе останется не больше одной связи.
    [LocalDbFact]
    public Task Edit_ConcurrentMovesCannotCreateCycle()
    {
        return WithCatalogAsync(async (db, service, storage, catalog) =>
        {
            var options = new DbContextOptionsBuilder<DataContext>().UseSqlServer(db.Database.GetConnectionString()).Options;
            await using var otherDb = new DataContext(options);
            var otherService = CreateService(otherDb, storage);

            var moves = await Task.WhenAll(
                service.SaveAsync(catalog.Accessories.Id, new CategoryFormModel
                {
                    Name = "Accessories", Description = "Cases and more", ParentId = catalog.Tablets.Id
                }, default),
                otherService.SaveAsync(catalog.Tablets.Id, new CategoryFormModel
                {
                    Name = "Tablets", Description = "Tablets and e-readers", ParentId = catalog.Accessories.Id
                }, default));

            Assert.Single(moves, result => result.Succeeded);
            var accessories = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == catalog.Accessories.Id);
            var tablets = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == catalog.Tablets.Id);
            Assert.False(accessories.ParentId == tablets.Id && tablets.ParentId == accessories.Id);
        });
    }

    // Если запись упала до commit, новая обложка не используется. Удаляем её из Blob,
    // но оставляем старый файл, на который по-прежнему ссылается категория.
    [LocalDbFact]
    public Task Edit_WhenWriteFailsBeforeCommit_RemovesOnlyTheNewCover()
    {
        return WithCatalogAsync(async (db, _, storage, catalog) =>
        {
            await using var failingDb = OpenWithInterceptor(db, new FailBeforeSave());
            var service = CreateService(failingDb, storage);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SaveAsync(catalog.Electronics.Id, NewCoverForm(), default));

            Assert.Equal("/images/cover-1.jpg", Assert.Single(storage.DeletedUrls));
            var saved = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == catalog.Electronics.Id);
            Assert.Equal(catalog.Electronics.ImageUrl, saved.ImageUrl);
        });
    }

    // Если приложение получило ошибку уже после commit, новая ссылка может быть в БД.
    // В этом случае нельзя удалять файл только потому, что запрос завершился ошибкой.
    [LocalDbFact]
    public Task Edit_WhenCommitMayHaveSucceeded_KeepsTheNewCover()
    {
        return WithCatalogAsync(async (db, _, storage, catalog) =>
        {
            await using var failingDb = OpenWithInterceptor(db, new FailAfterCommit());
            var service = CreateService(failingDb, storage);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.SaveAsync(catalog.Electronics.Id, NewCoverForm(), default));

            Assert.Empty(storage.DeletedUrls);
            var saved = await db.Categories.AsNoTracking().SingleAsync(category => category.Id == catalog.Electronics.Id);
            Assert.Equal("/images/cover-1.jpg", saved.ImageUrl);
        });
    }

    // При отправке формы с занятым именем Razor должен показать сообщение именно под Name.
    // Введённое описание и список родителей должны остаться в форме для повторной отправки.
    [LocalDbFact]
    public Task EditForm_ShowsTheDuplicateNameErrorAndKeepsTheForm()
    {
        return WithCatalogAsync(async (db, _, storage, catalog) =>
        {
            await using var app = await StartCategoryWebAppAsync(db, storage);
            using var client = app.GetTestClient();
            using var response = await PostEditAsync(client, catalog.Laptops.Id, "Accessories");
            string html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Matches("""<span\b[^>]*data-valmsg-for="Form\.Name"[^>]*>Name already taken</span>""", html);
            Assert.Contains("Entered category description", html);
            Assert.Contains("Electronics</option>", html);
            Assert.Equal(0, storage.UploadCount);
        });
    }

    // Если категорию уже удалили, POST открытой ранее формы вернёт 404,
    // даже если пользователь выбрал новую обложку. Новый файл не должен попасть в Blob.
    [LocalDbFact]
    public Task EditForm_WhenCategoryWasDeleted_ReturnsNotFoundWithoutUploading()
    {
        return WithCatalogAsync(async (db, service, storage, catalog) =>
        {
            Assert.Null(await service.DeleteAsync(catalog.Tablets.Id, default));
            await using var app = await StartCategoryWebAppAsync(db, storage);
            using var client = app.GetTestClient();
            using var response = await PostEditAsync(client, catalog.Tablets.Id, "New tablets", withCover: true);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(0, storage.UploadCount);
        });
    }

    // Страница дерева должна загрузить partial с обложкой для всех строк.
    // Для категории без фото проверяем, что вместо пустой картинки остаётся иконка.
    [LocalDbFact]
    public Task Index_RendersCategoryCoversAndTheFallbackIcon()
    {
        return WithCatalogAsync(async (db, _, storage, catalog) =>
        {
            await using var app = await StartCategoryWebAppAsync(db, storage);
            using var client = app.GetTestClient();
            using var response = await client.GetAsync("/Admin/Categories");
            string html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("src=\"/cover.jpg\"", html);
            string rowWithoutCover = Regex.Match(html, $"""(?s)<tr id="category-{catalog.Tablets.Id}"[^>]*>.*?</tr>""").Value;
            Assert.Contains("href=\"#i-layers\"", rowWithoutCover);
            Assert.DoesNotContain("<img", rowWithoutCover);
        });
    }

    private static async Task<WebApplication> StartCategoryWebAppAsync(DataContext db, TestStorage storage)
    {
        string? connection = db.Database.GetConnectionString();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AdminCategoriesController).Assembly.GetName().Name,
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseTestServer();
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication("TestCookie").AddCookie("TestCookie");
        builder.Services.AddAuthorization();
        builder.Services.AddDbContext<DataContext>(options => options.UseSqlServer(connection));
        builder.Services.AddSingleton<ICloudStorageService>(storage);
        builder.Services.AddScoped<AdminCategoryService>();
        builder.Services.AddScoped<AdminCategoryRepository>();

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
        app.MapGet("/test-antiforgery-token", (HttpContext context, IAntiforgery antiforgery) =>
        {
            return antiforgery.GetAndStoreTokens(context).RequestToken;
        });
        await app.StartAsync();
        return app;
    }

    private static async Task<HttpResponseMessage> PostEditAsync(HttpClient client, Guid id, string name, bool withCover = false)
    {
        using var tokenResponse = await client.GetAsync("/test-antiforgery-token");
        tokenResponse.EnsureSuccessStatusCode();
        string cookie = tokenResponse.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        string token = await tokenResponse.Content.ReadAsStringAsync();

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/Admin/Categories/Edit/{id}");
        request.Headers.Add("Cookie", cookie);
        var form = new MultipartFormDataContent();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        form.Add(new StringContent(name), "Form.Name");
        form.Add(new StringContent("Entered category description"), "Form.Description");
        if (withCover)
        {
            IFormFile image = TestImages.Create();
            var fileContent = new StreamContent(image.OpenReadStream());
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
            form.Add(fileContent, "Form.Image", image.FileName);
        }
        request.Content = form;
        return await client.SendAsync(request);
    }

    private static CategoryFormModel NewCoverForm()
    {
        return new CategoryFormModel
        {
            Name = "Electronics",
            Description = "Electronics and computers",
            Image = TestImages.Create()
        };
    }

    private static DataContext OpenWithInterceptor(DataContext db, IInterceptor interceptor)
    {
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseSqlServer(db.Database.GetConnectionString())
            .AddInterceptors(interceptor)
            .Options;
        return new DataContext(options);
    }

    private sealed class FailBeforeSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken ct = default)
        {
            throw new InvalidOperationException("Simulated write failure.");
        }
    }

    private sealed class FailAfterCommit : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken ct = default)
        {
            throw new InvalidOperationException("Simulated failure after commit.");
        }
    }

    // Разрешено удаление только пустой категории. Дочерние строки, товары и связи с акциями
    // не должны потеряться из-за каскада или очередности проверок.
    [LocalDbFact]
    public Task Delete_LeavesLinkedCategoriesAndRemovesAnEmptyLeaf()
    {
        return WithCatalogAsync(async (db, service, _, catalog) =>
        {
            Assert.Contains("subcategories", await service.DeleteAsync(catalog.Electronics.Id, default));
            Assert.Contains("products", await service.DeleteAsync(catalog.Gaming.Id, default));
            Assert.Contains("discount", await service.DeleteAsync(catalog.Accessories.Id, default));
            Assert.Null(await service.DeleteAsync(catalog.Tablets.Id, default));

            Assert.Equal(4, await db.Categories.CountAsync());
            Assert.Equal(2, await db.Products.CountAsync());
            Assert.Equal(1, await db.CategoryDiscounts.CountAsync());
            Assert.False(await db.Categories.AnyAsync(category => category.Id == catalog.Tablets.Id));
        });
    }

    // В категории может не остаться товаров, но пока на неё ссылается скидка продавца,
    // админка должна объяснить причину запрета и не доводить удаление до ошибки SQL.
    [LocalDbFact]
    public Task Delete_BlocksCategoryUsedBySellerDiscountEvenWithoutProducts()
    {
        return WithCatalogAsync(async (db, service, _, catalog) =>
        {
            var now = DateTime.UtcNow;
            db.Discounts.Add(new Discount
            {
                Name = "Tablet offer",
                SellerId = await db.Users.Select(user => user.Id).SingleAsync(),
                CategoryId = catalog.Tablets.Id,
                DiscountPercent = 10,
                StartDate = now,
                EndDate = now.AddDays(1)
            });
            await db.SaveChangesAsync();

            var rows = await service.GetTreeAsync(default);
            Assert.Contains("discount", Assert.Single(rows, row => row.Id == catalog.Tablets.Id).DeleteBlockReason);
            Assert.Contains("discount", await service.DeleteAsync(catalog.Tablets.Id, default));
            Assert.True(await db.Categories.AnyAsync(category => category.Id == catalog.Tablets.Id));
        });
    }

    private static async Task WithCatalogAsync(Func<DataContext, AdminCategoryService, TestStorage, Catalog, Task> test)
    {
        await LocalDatabase.RunAsync(async db =>
        {
            var electronics = MakeCategory("Electronics");
            var laptops = MakeCategory("Laptops", electronics);
            var gaming = MakeCategory("Gaming laptops", laptops);
            var tablets = MakeCategory("Tablets", electronics);
            tablets.ImageUrl = "";
            var accessories = MakeCategory("Accessories");
            var seller = new User { FirstName = "Demo", LastName = "Seller", Email = "seller@example.test", PasswordHash = "unused" };
            var brand = new Brand { Name = "Demo" };
            db.AddRange(tablets, new Product { Title = "Laptop", Category = gaming, Seller = seller, Brand = brand,
                Price = 500m, StockQuantity = 1, PrimaryImageUrl = "/laptop.jpg" },
                new Product { Title = "Camera", Category = electronics, Seller = seller, Brand = brand,
                    Price = 100m, StockQuantity = 1, PrimaryImageUrl = "/camera.jpg" });
            db.CategoryDiscounts.Add(new CategoryDiscount
            {
                Category = accessories,
                Discount = new Discount
                {
                    Name = "Accessories offer", ProductTitle = accessories.Name, DiscountPercent = 10,
                    StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(1)
                }
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var storage = new TestStorage();
            await test(db, CreateService(db, storage), storage, new(electronics, laptops, gaming, tablets, accessories));
        });
    }

    private static Category MakeCategory(string name, Category? parent = null)
    {
        return new Category { Name = name, ParentCategory = parent, Description = "Demo category", ImageUrl = "/cover.jpg" };
    }

    private static AdminCategoryService CreateService(DataContext db, TestStorage storage)
    {
        return new AdminCategoryService(new AdminCategoryRepository(db), storage, NullLogger<AdminCategoryService>.Instance);
    }

    private sealed record Catalog(Category Electronics, Category Laptops, Category Gaming, Category Tablets, Category Accessories);

    private sealed class TestStorage : ICloudStorageService
    {
        public int UploadCount { get; private set; }
        public List<string> DeletedUrls { get; } = new();

        public Task<string> SaveImageAsync(IFormFile file, CancellationToken cancellationToken = default)
        {
            UploadCount++;
            return Task.FromResult($"/images/cover-{UploadCount}.jpg");
        }

        public Task<bool> DeleteFileByUrlAsync(string fileUrl, CancellationToken cancellationToken = default)
        {
            DeletedUrls.Add(fileUrl);
            return Task.FromResult(true);
        }

        public Task<Stream?> GetFileAsync(string fileName, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }

        public Task<bool> DeleteFileByNameAsync(string blobName, CancellationToken cancellationToken = default)
        {
            throw new NotSupportedException();
        }
    }
}
