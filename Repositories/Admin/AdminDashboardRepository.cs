using AMZN.Data;
using AMZN.Models.Dashboard;
using AMZN.Shared.Limits;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Admin;

public class AdminDashboardRepository
{
    private const int StockPreviewSize = 4;
    private readonly DataContext _db;

    public AdminDashboardRepository(DataContext db)
    {
        _db = db;
    }

    public async Task<AdminDashboardSummary> GetSummaryAsync(Guid sellerId, bool includeCatalog, CancellationToken ct)
    {
        var products = _db.Products.AsNoTracking().Where(product => product.SellerId == sellerId);

        // Счётчик включает все товары с низким или нулевым остатком, а таблица показывает только первые четыре.
        var counts = await products.GroupBy(product => product.SellerId)
            .Select(group => new
            {
                ProductCount = group.Count(),
                RestockCount = group.Count(product => product.StockQuantity <= ProductLimits.LowStockThreshold)
            })
            .SingleOrDefaultAsync(ct);

        IReadOnlyList<AdminDashboardStockItem> stockItems = [];
        if (counts is { RestockCount: > 0 })
        {
            stockItems = await products.Where(product => product.StockQuantity <= ProductLimits.LowStockThreshold)
                .OrderBy(product => product.StockQuantity)
                .ThenBy(product => product.Title)
                .ThenBy(product => product.Id)
                .Take(StockPreviewSize)
                .Select(product => new AdminDashboardStockItem(product.Id, product.Title, product.StockQuantity))
                .ToListAsync(ct);
        }

        AdminDashboardCatalogCounts? catalog = null;
        if (includeCatalog)
        {
            catalog = new AdminDashboardCatalogCounts(
                await _db.Brands.CountAsync(ct),
                await _db.Categories.CountAsync(ct),
                await _db.Discounts.CountAsync(discount => discount.SellerId == sellerId, ct));
        }

        return new AdminDashboardSummary(counts?.ProductCount ?? 0, counts?.RestockCount ?? 0, stockItems, catalog);
    }
}
