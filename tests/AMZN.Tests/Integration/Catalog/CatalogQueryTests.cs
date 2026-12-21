using System.Data.SqlTypes;
using AMZN.Data.Entities;
using AMZN.Repositories.Products;
using AMZN.Repositories.Products.Queries;
using AMZN.Shared.Limits;
using AMZN.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Integration.Catalog;

public class CatalogQueryTests
{
    // Проверяем варианты отдельными Fact: Test Explorer может найти пропущенную
    // LocalDB Theory без аргументов, а затем запустить её с включённой LocalDB.

    // При одинаковых ценах сортировка от дешёвых к дорогим не теряет и не повторяет товары.
    [LocalDbFact]
    public Task CatalogPages_PriceAscendingUsesStableOrder()
    {
        return AssertStableCatalogPagesAsync("price_asc");
    }

    // При одинаковых ценах сортировка от дорогих к дешёвым не теряет и не повторяет товары.
    [LocalDbFact]
    public Task CatalogPages_PriceDescendingUsesStableOrder()
    {
        return AssertStableCatalogPagesAsync("price_desc");
    }

    // Сортировка по новизне возвращает стабильные страницы при одинаковых датах.
    [LocalDbFact]
    public Task CatalogPages_NewestUsesStableOrder()
    {
        return AssertStableCatalogPagesAsync("newest");
    }

    // Сортировка Featured возвращает стабильные страницы при равных ключах сортировки.
    [LocalDbFact]
    public Task CatalogPages_FeaturedUsesStableOrder()
    {
        return AssertStableCatalogPagesAsync("featured");
    }

    // Сортировка по рейтингу возвращает стабильные страницы, если оценки не различаются.
    [LocalDbFact]
    public Task CatalogPages_RatingUsesStableOrder()
    {
        return AssertStableCatalogPagesAsync("rating");
    }

    // Id задаёт порядок при равных ключах: страницы не пересекаются и вместе возвращают все товары.
    private static Task AssertStableCatalogPagesAsync(string sort)
    {
        return TestCatalog.RunAsync(async (db, _, products) =>
        {
            var repository = new ProductRepository(db);
            var expected = products.OrderBy(p => new SqlGuid(p.Id)).Select(p => p.Id).ToArray();
            var query = new ProductListQueryParams { Sort = sort };
            var first = await repository.GetCatalogProductsAsync(query, 0, 20, null);
            var second = await repository.GetCatalogProductsAsync(query, 20, 20, null);
            var repeated = await repository.GetCatalogProductsAsync(query, 0, 20, null);
            Assert.Equal(first.Select(row => row.Product.Id), repeated.Select(row => row.Product.Id));
            Assert.Equal(expected, first.Concat(second).Select(row => row.Product.Id));
        });
    }

    // Вторая страница содержит остаток выборки, а поиск без совпадений возвращает пустой список.
    [LocalDbFact]
    public Task SellerPages_ReturnRemainingProductsAndHandleEmptySearch()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var repository = new ProductRepository(db);

            var sellerPage = await repository.GetSellerProductsAsync(seller.Id,
                new SellerProductsQuery { Search = "Tablet", Sort = "price-desc", Page = 2, PageSize = 20 }, default);
            Assert.Equal(products.Count, sellerPage.TotalItems);
            Assert.Equal(2, sellerPage.Page);
            Assert.Equal(products.Count - 20, sellerPage.Items.Count);
            Assert.Empty((await repository.GetSellerProductsAsync(seller.Id,
                new SellerProductsQuery { Search = "missing", PageSize = 20 }, default)).Items);
        });
    }

    // В списке продавца поиск, категория, бренд и остаток применяются до подсчёта и разбивки на страницы.
    // Нулевой остаток не считается низким, а чужие товары не видны ни в списке, ни в вариантах фильтров.
    [LocalDbFact]
    public Task SellerProducts_CombinesFiltersBeforePagingAndKeepsOtherSellersOut()
    {
        return TestCatalog.RunAsync(async (db, seller, products) =>
        {
            var category = new Category { Name = "Accessories", Description = "", ImageUrl = "/accessories.png" };
            var brand = new Brand { Name = "Accessories brand" };
            var otherSeller = new User { FirstName = "Other", LastName = "Seller", Email = "other@example.test", PasswordHash = "unused" };
            var foreignCategory = new Category { Name = "Foreign category", Description = "", ImageUrl = "/foreign.png" };
            var foreignBrand = new Brand { Name = "Foreign brand" };
            db.AddRange(category, brand, otherSeller, foreignCategory, foreignBrand);

            for (int index = 0; index < 7; index++)
            {
                Product row = (await db.Products.FindAsync(products[index].Id))!;
                row.Title = index == 5 ? "Headphones" : $"Selected {index}";
                row.StockQuantity = index switch
                {
                    0 => 1,
                    2 => 0,
                    6 => ProductLimits.LowStockThreshold + 1,
                    _ => ProductLimits.LowStockThreshold
                };
                if (index == 3)
                    row.Brand = brand;
                if (index == 4)
                    row.Category = category;
            }

            db.Products.Add(new Product
            {
                Seller = otherSeller, CategoryId = products[0].CategoryId, BrandId = products[0].BrandId,
                Title = "Selected other seller", Price = 100m, StockQuantity = 1, PrimaryImageUrl = "/tablet.png"
            });
            db.Products.Add(new Product
            {
                Seller = otherSeller, Category = foreignCategory, Brand = foreignBrand,
                Title = "Other seller only", Price = 100m, StockQuantity = 1, PrimaryImageUrl = "/tablet.png"
            });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            var repository = new ProductRepository(db);
            var low = await repository.GetSellerProductsAsync(seller.Id, new SellerProductsQuery
            {
                Search = "Selected", CategoryId = products[0].CategoryId, BrandId = products[0].BrandId,
                Stock = SellerStockFilter.Low, Sort = "title", Page = 2, PageSize = 1
            }, default);
            Assert.Equal(2, low.TotalItems);
            Assert.Equal(4, low.Counts.All);
            Assert.Equal(2, low.Counts.Low);
            Assert.Equal(1, low.Counts.Out);
            Assert.Equal(2, low.Page);
            var lowProduct = Assert.Single(low.Items);
            Assert.Equal(products[1].Id, lowProduct.Id);
            Assert.Equal("Tablets", lowProduct.CategoryName);

            var emptyStock = await repository.GetSellerProductsAsync(seller.Id,
                new SellerProductsQuery { Stock = SellerStockFilter.Out, PageSize = 20 }, default);
            Assert.Equal(products[2].Id, Assert.Single(emptyStock.Items).Id);

            var categoryOptions = await repository.GetSellerCategoriesAsync(seller.Id, default);
            var brandOptions = await repository.GetSellerBrandsAsync(seller.Id, default);
            Assert.Collection(categoryOptions,
                option => Assert.Equal(category.Id, option.Id), option => Assert.Equal(products[0].CategoryId, option.Id));
            Assert.Collection(brandOptions,
                option => Assert.Equal(brand.Id, option.Id), option => Assert.Equal(products[0].BrandId, option.Id));
        });
    }

    // В отличие от главной, фильтр каталога включает точное совпадение с нижней границей.
    [LocalDbFact]
    public Task Catalog_MinRatingIncludesExactMatchAndSkipsUnratedProducts()
    {
        return TestCatalog.RunAsync(async (db, _, products) =>
        {
            var id = products[0].Id;
            await db.Products.Where(p => p.Id == id).ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.RatingCount, 2).SetProperty(p => p.RatingSum, 5));
            var repository = new ProductRepository(db);
            var query = new ProductListQueryParams { MinRating = 2.5m, Sort = "rating" };
            var result = await repository.GetCatalogProductsAsync(query, 0, 20, null);
            Assert.Equal(id, Assert.Single(result).Product.Id);
        });
    }
}
