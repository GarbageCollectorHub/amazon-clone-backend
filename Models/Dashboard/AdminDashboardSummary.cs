namespace AMZN.Models.Dashboard;

public sealed record AdminDashboardSummary(
    int ProductCount,
    int RestockCount,
    IReadOnlyList<AdminDashboardStockItem> StockItems,
    AdminDashboardCatalogCounts? Catalog);

public sealed record AdminDashboardStockItem(Guid Id, string Title, int StockQuantity);

public sealed record AdminDashboardCatalogCounts(int BrandCount, int CategoryCount, int PromotionCount);
