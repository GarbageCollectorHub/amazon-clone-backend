using AMZN.Data.Entities;
using AMZN.Models.Discounts;
using AMZN.Repositories.Products;
using AMZN.Repositories.Products.Queries;
using AMZN.Repositories.Home;
using AMZN.Repositories.Search;
using AMZN.Services.Admin;
using AMZN.Shared.Mapping;
using AMZN.Tests.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace AMZN.Tests.Integration.Discounts;

public class SellerDiscountTests
{
    // На общей категории продавец может создать скидку только для себя. Чужой товар
    // нельзя передать в форме, а чужая скидка не видна и не завершается по её ID.
    [LocalDbFact]
    public Task SellerDiscount_WritesAndReadsStayWithOwner()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var now = new DateTimeOffset(2026, 12, 13, 14, 0, 0, TimeSpan.Zero);
            var clock = new DiscountTestClock(now);
            var anotherSeller = new User
            {
                FirstName = "Other", LastName = "Seller", Email = "discount-owner@example.test", PasswordHash = "unused"
            };
            db.Add(anotherSeller);
            await db.SaveChangesAsync();
            var service = new SellerDiscountService(db, clock);
            var form = new SellerDiscountForm
            {
                Name = "Tablet offer", ForCategory = true, CategoryId = products[0].CategoryId,
                Percent = 15, Starts = new DateOnly(2026, 12, 14), Ends = new DateOnly(2026, 12, 14)
            };
            Assert.NotNull(await service.SaveAsync(anotherSeller.Id, null, new SellerDiscountForm
            {
                Name = form.Name, ProductId = products[0].Id, Percent = form.Percent,
                Starts = form.Starts, Ends = form.Ends
            }, default));
            Assert.NotNull(await service.SaveAsync(anotherSeller.Id, null, form, default));
            Assert.Null(await service.SaveAsync(seller.Id, null, form, default));

            var scheduled = Assert.Single((await service.ListAsync(seller.Id, DiscountStatus.Scheduled, default)).Rows);
            Assert.Equal(new DateTime(2026, 12, 15), scheduled.EndUtc);
            Assert.Equal("Tablets", scheduled.Target);
            Assert.Null(await service.FindAsync(anotherSeller.Id, scheduled.Id, default));
            Assert.Empty((await service.ListAsync(anotherSeller.Id, DiscountStatus.All, default)).Rows);
            Assert.Equal("", (await service.SaveAsync(anotherSeller.Id, scheduled.Id, form, default))?.Key);

            form.Percent = 25;
            Assert.Null(await service.SaveAsync(seller.Id, scheduled.Id, form, default));
            clock.UtcNow = now.AddDays(1);
            var repository = new ProductRepository(db);
            Assert.Equal(75m, (await repository.GetFinalPricesAsync([products[0].Id], clock.UtcNow.UtcDateTime))[products[0].Id]);
            Assert.False(await service.EndAsync(anotherSeller.Id, scheduled.Id, default));
            Assert.True(await service.EndAsync(seller.Id, scheduled.Id, default));
            Assert.Equal(DiscountStatus.Ended, (await service.FindAsync(seller.Id, scheduled.Id, default))!.Status);
            Assert.Equal(100m, (await repository.GetFinalPricesAsync([products[0].Id], clock.UtcNow.UtcDateTime))[products[0].Id]);
        });
    }

    // Вкладка фильтрует строки, но не счётчики. В момент начала скидка уже активна,
    // в момент окончания — нет. Скидки без владельца не входят даже в All.
    [LocalDbFact]
    public Task DiscountTabs_CountAllSellerStatusesAtTheSameTime()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var now = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
            foreach (int day in new[] { -1, 0, 1, 2 })
            {
                db.Discounts.Add(new Discount
                {
                    Name = "Tablet sale", SellerId = seller.Id, ProductId = products[0].Id,
                    DiscountPercent = 10, StartDate = now.UtcDateTime.AddDays(day),
                    EndDate = now.UtcDateTime.AddDays(day + 1)
                });
            }
            db.Discounts.Add(new Discount
            {
                Name = "Legacy sale", ProductTitle = products[0].Title, DiscountPercent = 20,
                StartDate = now.UtcDateTime, EndDate = now.UtcDateTime.AddDays(1)
            });
            await db.SaveChangesAsync();

            var service = new SellerDiscountService(db, new DiscountTestClock(now));
            foreach (var filter in Enum.GetValues<DiscountStatus>())
            {
                var list = await service.ListAsync(seller.Id, filter, default);
                Assert.Equal(4, list.Counts[DiscountStatus.All]);
                Assert.Equal(1, list.Counts[DiscountStatus.Active]);
                Assert.Equal(2, list.Counts[DiscountStatus.Scheduled]);
                Assert.Equal(1, list.Counts[DiscountStatus.Ended]);
                Assert.Equal(list.Counts[filter], list.Rows.Count);
                if (filter != DiscountStatus.All)
                    Assert.All(list.Rows, row => Assert.Equal(filter, row.Status));
            }
        });
    }

    private sealed class DiscountTestClock(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
        public override DateTimeOffset GetUtcNow() => UtcNow;
    }

    // Скидки из БД меняют цену и порядок до Take(1). Другая витрина в той же категории
    // сохраняет свою цену, а старые скидки без владельца не дают дополнительной скидки.
    [LocalDbFact]
    public Task FinalPrice_SortsDiscountedProductFirstInSql()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var now = DateTime.UtcNow;
            var target = products.Last();
            var otherSeller = new User { FirstName = "Other", LastName = "Seller", Email = "price-other@example.test", PasswordHash = "unused" };
            var otherProduct = new Product
            {
                Seller = otherSeller, CategoryId = target.CategoryId, BrandId = target.BrandId,
                Title = "Another seller's tablet", Price = 100m, PrimaryImageUrl = "/tablet.png"
            };
            var productDiscount = new Discount
            {
                Name = "Tablet offer", SellerId = seller.Id, ProductId = target.Id, DiscountPercent = 50,
                StartDate = now.AddDays(-1), EndDate = now.AddDays(1)
            };
            var categoryDiscount = new Discount
            {
                Name = "Category offer", SellerId = seller.Id, CategoryId = target.CategoryId, DiscountPercent = 25,
                StartDate = now.AddDays(-1), EndDate = now.AddDays(1)
            };
            var legacyDiscount = new Discount
            {
                Name = "Legacy offer", ProductTitle = target.Title, DiscountPercent = 90,
                StartDate = now.AddDays(-1), EndDate = now.AddDays(1)
            };
            db.AddRange(otherProduct, productDiscount, categoryDiscount, legacyDiscount);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var repository = new ProductRepository(db);
            var filter = new ProductListQueryParams { Sort = "price_asc", MaxPrice = 75m };
            var first = Assert.Single(await repository.GetCatalogProductsAsync(filter, 0, 1, null, priceAtUtc: now));
            Assert.Equal(target.Id, first.Product.Id);
            Assert.Equal(target.Price / 2m, first.FinalPrice);
            Assert.Equal(products.Count, await repository.CountCatalogProductsAsync(filter, null, priceAtUtc: now));
            var price = (await repository.GetDetailsByIdAsync(target.Id))!.ToDetailsDto().Price;
            Assert.Equal(50m, price.Current);
            Assert.Equal(100m, price.Original);
            var rules = db.Discounts.SelectSellerDiscountRules();
            Assert.Equal(75m, await db.Products.Where(p => p.Id == products[0].Id)
                .WithFinalPrice(rules, now).Select(p => p.FinalPrice).SingleAsync());
            Assert.Equal(100m, await db.Products.Where(p => p.Id == otherProduct.Id)
                .WithFinalPrice(rules, now).Select(p => p.FinalPrice).SingleAsync());

            await db.Products.Where(p => p.Id == target.Id).ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.RatingSum, 5).SetProperty(p => p.RatingCount, 1));
            var featured = Assert.Single(await new HomeRepository(db).GetTopRatedProductsUnderPriceAsync(75m, 2.5m, 1));
            Assert.Equal(50m, featured.ToCardDto().Price.Current);
            var suggestion = Assert.Single(await new SearchRepository(db).GetProductSuggestionsAsync(target.Title, 1));
            Assert.Equal(50m, suggestion.ToSearchSuggestionDto().Price.Current);

        });
    }

    // Даже если сохранение обойдёт форму, SQL не принимает скидку продавца без цели
    // либо одновременно с товаром и категорией.
    [LocalDbFact]
    public Task SellerDiscount_RequiresExactlyOneTargetInDatabase()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var now = DateTime.UtcNow;
            var product = products[0];
            foreach (bool setBothTargets in new[] { false, true })
            {
                db.Discounts.Add(new Discount
                {
                    Name = "Invalid target", SellerId = seller.Id, DiscountPercent = 15,
                    ProductId = setBothTargets ? product.Id : null,
                    CategoryId = setBothTargets ? product.CategoryId : null,
                    StartDate = now, EndDate = now.AddDays(1)
                });
                var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
                Assert.Contains("CK_Discount_Target", Assert.IsType<SqlException>(error.InnerException).Message);
                db.ChangeTracker.Clear();
            }
        });
    }

    // Переход со старой схемы сохраняет скидку, связь и обе цены. После появления
    // скидки продавца откат не должен удалять данные о её владельце.
    [LocalDbFact]
    public Task SellerDiscountMigration_PreservesLegacyDataAndBlocksUnsafeRollback()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            const string previousMigration = "20261213000000_RenamePromotionsToDiscounts";
            var product = products[0];
            var discountId = Guid.NewGuid();
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(previousMigration);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [AMZN].[Products] SET [OriginalPrice] = 120 WHERE [Id] = {product.Id};
                INSERT INTO [AMZN].[Discounts]
                    ([Id], [Name], [ProductTitle], [DiscountPercent], [CreatedAt], [StartDate], [EndDate], [IsApplied])
                VALUES ({discountId}, N'Legacy offer', {product.Title}, 10, SYSUTCDATETIME(),
                    SYSUTCDATETIME(), DATEADD(day, 1, SYSUTCDATETIME()), 1);
                INSERT INTO [AMZN].[ProductDiscounts] ([Id], [ProductId], [DiscountId])
                VALUES ({Guid.NewGuid()}, {product.Id}, {discountId});
                """);
            const string targetsMigration = "20261213114620_AddSellerDiscountTargets";
            await migrator.MigrateAsync(targetsMigration);
            var blocked = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync());
            Assert.Equal(50002, blocked.Number);
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE [AMZN].[Discounts] SET [IsApplied] = 0 WHERE [Id] = {discountId}");
            await migrator.MigrateAsync();
            var legacy = await db.Discounts.SingleAsync(discount => discount.Id == discountId);
            Assert.Null(legacy.SellerId);
            Assert.False(legacy.IsApplied);
            Assert.Equal(product.Id, await db.ProductDiscounts.Where(link => link.DiscountId == discountId)
                .Select(link => link.ProductId).SingleAsync());
            var stored = await db.Products.SingleAsync(p => p.Id == product.Id);
            Assert.Equal(100m, stored.Price);
            Assert.Equal(120m, await db.Database.SqlQuery<decimal>($"SELECT [OriginalPrice] AS [Value] FROM [AMZN].[Products] WHERE [Id] = {product.Id}").SingleAsync());

            var now = DateTime.UtcNow;
            db.Discounts.Add(new Discount
            {
                Name = "Seller offer", SellerId = seller.Id, ProductId = product.Id, DiscountPercent = 15,
                StartDate = now, EndDate = now.AddDays(1)
            });
            await db.SaveChangesAsync();

            var error = await Assert.ThrowsAsync<SqlException>(() => migrator.MigrateAsync(previousMigration));
            Assert.Equal(50001, error.Number);
            Assert.True(await db.Discounts.AnyAsync(discount => discount.SellerId == seller.Id
                && discount.ProductId == product.Id));
        });
    }
}
