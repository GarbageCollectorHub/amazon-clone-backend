using AMZN.Data;
using AMZN.Data.Entities;

namespace AMZN.Tests.Infrastructure;

internal static class TestCatalog
{
    public static Task RunAsync(Func<DataContext, User, List<Product>, Task> test)
    {
        return LocalDatabase.RunAsync(async db =>
        {
            var seller = new User { FirstName = "Demo", LastName = "Seller", Email = "seller@example.test", PasswordHash = "unused" };
            var category = new Category { Name = "Tablets", Description = "", ImageUrl = "/tablet.png" };
            var brand = new Brand { Name = "Demo" };
            var created = new DateTime(2026, 1, 1);
            var products = Enumerable.Range(1, 23).Select(number =>
            {
                return new Product
                {
                    Seller = seller, Category = category, Brand = brand, Title = $"Tablet {number:00}",
                    Price = 100m, CreatedAt = created, PrimaryImageUrl = "/tablet.png", StockQuantity = 5
                };
            }).ToList();
            db.AddRange(products);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            await test(db, seller, products);
        });
    }
}
