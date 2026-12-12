using AMZN.Data;
using AMZN.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Discounts;

public class DiscountRepository : IDiscountRepository
{
    private readonly DataContext _dataContext;

    public DiscountRepository(DataContext dataContext)
    {
        _dataContext = dataContext;
    }

    public Task<bool> NameExistsAsync(string name)
    {
        return _dataContext.Discounts.AnyAsync(p => p.Name == name);
    }

    public async Task AddProductDiscountAsync(Discount discount)
    {
        _dataContext.Discounts.Add(discount);
        var productId = await _dataContext.Products.Where(p => p.Title == discount.ProductTitle)
            .Select(p => (Guid?)p.Id).FirstOrDefaultAsync();
        if (productId.HasValue)
        {
            _dataContext.ProductDiscounts.Add(new()
            {
                ProductId = productId.Value,
                DiscountId = discount.Id
            });
        }

        await _dataContext.SaveChangesAsync();
    }

    public async Task AddCategoryDiscountAsync(Discount discount)
    {
        _dataContext.Discounts.Add(discount);
        var categoryId = await _dataContext.Categories.Where(c => c.Name == discount.ProductTitle)
            .Select(c => (Guid?)c.Id).FirstOrDefaultAsync();
        if (categoryId.HasValue)
        {
            _dataContext.CategoryDiscounts.Add(new()
            {
                CategoryId = categoryId.Value,
                DiscountId = discount.Id
            });
        }

        await _dataContext.SaveChangesAsync();
    }

    public async Task ApplyDiscountAsync(Discount discount)
    {
        decimal priceMultiplier = (100 - discount.DiscountPercent) / 100m;

        // Повторное применение считает скидку от исходной цены, а не от уже сниженной.
        int updated = await GetProductsForDiscount(discount.Id).ExecuteUpdateAsync(setters => setters
            .SetProperty(p => p.OriginalPrice, p => p.OriginalPrice ?? p.CurrentPrice)
            .SetProperty(p => p.CurrentPrice, p => (p.OriginalPrice ?? p.CurrentPrice) * priceMultiplier));

        if (updated == 0)
            return;

        discount.IsApplied = true;
        await _dataContext.SaveChangesAsync();
    }

    public async Task RemoveDiscountAsync(Discount discount)
    {
        await GetProductsForDiscount(discount.Id)
            .Where(p => p.OriginalPrice != null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(p => p.CurrentPrice, p => p.OriginalPrice ?? p.CurrentPrice)
                .SetProperty(p => p.OriginalPrice, (decimal?)null));

        discount.IsApplied = false;
        await _dataContext.SaveChangesAsync();
    }

    public Task<List<Discount>> GetAppliedDiscountsOutsideScheduleAsync(DateTime now)
    {
        return _dataContext.Discounts
            .Where(p => p.IsApplied && (now < p.StartDate || now >= p.EndDate))
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync();
    }

    public Task<List<Discount>> GetActiveDiscountsAsync(DateTime now, bool includeApplied)
    {
        var query = _dataContext.Discounts.Where(p => p.StartDate <= now && now < p.EndDate);
        if (!includeApplied)
            query = query.Where(p => !p.IsApplied);

        return query.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id).ToListAsync();
    }

    private IQueryable<Product> GetProductsForDiscount(Guid discountId)
    {
        var directProductIds = _dataContext.ProductDiscounts
            .Where(link => link.DiscountId == discountId)
            .Select(link => link.ProductId);
        var categoryIds = _dataContext.CategoryDiscounts
            .Where(link => link.DiscountId == discountId)
            .Select(link => link.CategoryId);

        return _dataContext.Products.Where(p => directProductIds.Contains(p.Id) || categoryIds.Contains(p.CategoryId));
    }
}
