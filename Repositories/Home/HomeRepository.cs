using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.DTOs.Home;
using AMZN.Repositories.Products.Queries;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Home
{
    public class HomeRepository : IHomeRepository
    {
        private readonly DataContext _db;

        public HomeRepository(DataContext db)
        {
            _db = db;
        }

        public Task<List<Category>> GetAllCategoriesAsync(CancellationToken ct = default)
        {
            return _db.Categories
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .ToListAsync(ct);
        }

        private IQueryable<Product> RatedProducts(decimal minRating)
        {
            // SQL Server может вычислить деление до проверки RatingCount > 0.
            // Для положительного числа оценок сравнение через умножение даёт тот же результат.
            return _db.Products.AsNoTracking()
                .Where(p => p.StockQuantity > 0 && p.RatingCount > 0)
                .Where(p => p.RatingSum > minRating * p.RatingCount);
        }

        public Task<List<CategoryProductCountsDto>> GetCategoryProductCountsAsync(decimal minRating, CancellationToken ct = default)
        {
            return RatedProducts(minRating)
                .GroupBy(x => x.CategoryId)
                .Select(group => new CategoryProductCountsDto
                {
                    CategoryId = group.Key,
                    ProductCount = group.Count(),
                    RatingCount = group.Sum(x => x.RatingCount)
                })
                .ToListAsync(ct);
        }

        public Task<List<PricedProduct>> GetTopRatedProductsForCategoriesAsync(List<Guid> categoryIds, decimal minRating, int take, CancellationToken ct = default)
        {
            if (categoryIds.Count == 0)
                return Task.FromResult(new List<PricedProduct>());

            return RatedProducts(minRating)
                .Where(x => categoryIds.Contains(x.CategoryId))
                .OrderByDescending(x => x.RatingCount)
                .ThenByDescending(x => x.RatingCount > 0 ? (decimal)x.RatingSum / x.RatingCount : 0m)
                .ThenByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Title)
                .Take(take)
                .WithFinalPrice(_db.Discounts, DateTime.UtcNow)
                .ToListAsync(ct);
        }

        public Task<List<PricedProduct>> GetTopRatedProductsAsync(decimal minRating, int take, CancellationToken ct = default)
        {
            return RatedProducts(minRating)
                .OrderByDescending(x => x.RatingCount)
                .ThenByDescending(x => x.RatingCount > 0 ? (decimal)x.RatingSum / x.RatingCount : 0m)
                .ThenByDescending(x => x.CreatedAt)
                .ThenBy(x => x.Title)
                .Take(take)
                .WithFinalPrice(_db.Discounts, DateTime.UtcNow)
                .ToListAsync(ct);
        }

        public Task<List<PricedProduct>> GetTopRatedProductsUnderPriceAsync(
            decimal maxPrice,
            decimal minRating,
            int take,
            CancellationToken ct = default)
        {
            return RatedProducts(minRating)
                .WithFinalPrice(_db.Discounts, DateTime.UtcNow)
                .Where(x => x.FinalPrice <= maxPrice)
                .OrderByDescending(x => x.Product.RatingCount)
                .ThenByDescending(x => x.Product.RatingCount > 0 ? (decimal)x.Product.RatingSum / x.Product.RatingCount : 0m)
                .ThenByDescending(x => x.Product.CreatedAt)
                .ThenBy(x => x.Product.Title)
                .Take(take)
                .ToListAsync(ct);
        }

        public Task<List<PricedProduct>> GetProductsByIdsAsync(List<Guid> productIds, CancellationToken ct = default)
        {
            if (productIds.Count == 0)
                return Task.FromResult(new List<PricedProduct>());

            return _db.Products
                .AsNoTracking()
                .Where(x => productIds.Contains(x.Id) && x.StockQuantity > 0)
                .WithFinalPrice(_db.Discounts, DateTime.UtcNow)
                .ToListAsync(ct);
        }
    }
}
