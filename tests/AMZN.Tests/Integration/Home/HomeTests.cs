using AMZN.Repositories.Home;
using AMZN.Services.Home;
using AMZN.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AMZN.Tests.Integration.Home;

public class HomeTests
{
    // Для подборок рейтинг должен быть строго выше 2.5, а цена ровно $20 ещё подходит.
    [LocalDbFact]
    public Task Home_UsesRatingStockAndPriceBoundaries()
    {
        return TestCatalog.RunAsync(async (db, _, products) =>
        {
            var rows = await db.Products.OrderBy(p => p.Title).Take(5).ToListAsync();
            foreach (var row in rows)
            {
                row.Price = 20m;
                row.RatingCount = 3;
                row.RatingSum = 8;
            }
            rows[0].RatingCount = 2;
            rows[0].RatingSum = 5;
            rows[1].StockQuantity = 0;
            rows[2].RatingCount = rows[2].RatingSum = 0;
            rows[3].Price = 20.01m;
            await db.SaveChangesAsync();

            var service = new HomeService(new HomeRepository(db));
            var home = await service.GetHomeAsync(default);
            var expected = new[] { rows[3].Id, rows[4].Id };
            Assert.Equal(expected, home.PopularProducts.Select(p => p.Id));
            Assert.Equal(expected, home.MoreProducts.Select(p => p.Id));
            Assert.Equal(rows[4].Id, Assert.Single(home.ProductsUnderTwenty).Id);
        });
    }

    // История просмотров сохраняет порядок покупателя, даже если товар ещё не оценили.
    [LocalDbFact]
    public Task LastViewed_KeepsRequestedOrderAndSkipsMissingAndOutOfStock()
    {
        return TestCatalog.RunAsync(async (db, _, products) =>
        {
            var unavailable = products[1].Id;
            await db.Products.Where(p => p.Id == unavailable)
                .ExecuteUpdateAsync(update => update.SetProperty(p => p.StockQuantity, 0));

            var service = new HomeService(new HomeRepository(db));
            var cards = await service.GetLastViewedAsync(
                [products[2].Id, Guid.NewGuid(), unavailable, products[0].Id], default);
            Assert.Equal(new[] { products[2].Id, products[0].Id }, cards.Select(p => p.Id));
        });
    }
}
