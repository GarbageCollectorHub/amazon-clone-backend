using System.Security.Claims;
using AMZN.Controllers.Admin;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Models.Dashboard;
using AMZN.Repositories.Admin;
using AMZN.Shared.Limits;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Integration.Dashboard;

public class AdminDashboardTests
{
    // Без корректного ID в учётных данных нельзя открывать сводку: иначе запрос к БД не будет привязан к продавцу.
    [Fact]
    public async Task Summary_WithoutValidSellerId_ReturnsForbiddenWithoutQueryingDatabase()
    {
        await using var db = new DataContext(new DbContextOptionsBuilder<DataContext>().Options);
        var controller = CreateController(db, "invalid", UserRole.User);

        Assert.IsType<ForbidResult>(await controller.Summary(default));
    }

    // Продавец видит только свои товары, даже если у другого продавца тоже закончились остатки.
    // В счётчик попадают все позиции с остатком от нуля до порога, а в таблицу — только четыре с наименьшим остатком.
    // Для того же продавца с ролью Admin к сводке добавляются общие счётчики каталога.
    [LocalDbFact]
    public async Task Summary_ScopesProductsToSellerAndCatalogCountsToAdmin()
    {
        // Тест не использует строку подключения приложения и удаляет только собственную базу.
        string connection = $@"Server=(localdb)\MSSQLLocalDB;Database=AmznDashboardTests_{Guid.NewGuid():N};Integrated Security=True;TrustServerCertificate=True;";
        await using var db = new DataContext(new DbContextOptionsBuilder<DataContext>().UseSqlServer(connection).Options);
        try
        {
            await db.Database.MigrateAsync();
            var seller = new User { FirstName = "Demo", LastName = "Seller", Email = "seller@example.test", PasswordHash = "unused" };
            var otherSeller = new User { FirstName = "Other", LastName = "Seller", Email = "other@example.test", PasswordHash = "unused" };
            var category = new Category { Name = "Tablets", Description = "", ImageUrl = "/tablet.png" };
            var brand = new Brand { Name = "Demo" };
            const int lowStock = ProductLimits.LowStockThreshold;

            db.AddRange(
                BuildProduct(seller, "Zero", 0),
                BuildProduct(seller, "One left", 1),
                BuildProduct(seller, "Two left", 2),
                BuildProduct(seller, "A at the limit", lowStock),
                BuildProduct(seller, "B at the limit", lowStock),
                BuildProduct(seller, "Above the limit", lowStock + 1),
                BuildProduct(otherSeller, "Other seller's product", 0));
            db.Discounts.Add(new Discount
            {
                Name = "Demo discount", ProductTitle = "Zero",
                StartDate = new DateTime(2026, 1, 1), EndDate = new DateTime(2026, 2, 1), DiscountPercent = 10
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var sellerController = CreateController(db, seller.Id.ToString(), UserRole.User);
            var sellerResult = Assert.IsType<JsonResult>(await sellerController.Summary(default));
            var sellerSummary = Assert.IsType<AdminDashboardSummary>(sellerResult.Value);

            Assert.Equal(6, sellerSummary.ProductCount);
            Assert.Equal(5, sellerSummary.RestockCount);
            Assert.Null(sellerSummary.Catalog);
            Assert.Equal(new[] { "Zero", "One left", "Two left", "A at the limit" },
                sellerSummary.StockItems.Select(item => item.Title));

            var adminController = CreateController(db, seller.Id.ToString(), UserRole.Admin);
            var adminResult = Assert.IsType<JsonResult>(await adminController.Summary(default));
            var adminSummary = Assert.IsType<AdminDashboardSummary>(adminResult.Value);

            Assert.Equal(sellerSummary.ProductCount, adminSummary.ProductCount);
            Assert.Equal(new AdminDashboardCatalogCounts(1, 1, 1), adminSummary.Catalog);

            Product BuildProduct(User owner, string title, int stock)
            {
                return new Product
                {
                    Seller = owner, Category = category, Brand = brand, Title = title,
                    CurrentPrice = 100m, PrimaryImageUrl = "/tablet.png", StockQuantity = stock
                };
            }
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static AdminDashboardController CreateController(DataContext db, string sellerId, UserRole role)
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, sellerId),
            new Claim(ClaimTypes.Role, role.ToString())
        }, "test");
        var context = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        return new AdminDashboardController(new AdminDashboardRepository(db))
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
    }

    private sealed class LocalDbFactAttribute : FactAttribute
    {
        public LocalDbFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("AMZN_TEST_LOCALDB") != "1")
                Skip = "Set AMZN_TEST_LOCALDB=1 to run these tests against SQL Server LocalDB.";
        }
    }
}
