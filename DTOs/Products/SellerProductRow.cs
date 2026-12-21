using AMZN.DTOs.Common;

namespace AMZN.DTOs.Products;

public sealed record StockCounts(int All, int Low, int Out);

public sealed class SellerProductsPage : PagedResult<SellerProductRow>
{
    public required StockCounts Counts { get; init; }
}

public record SellerProductRow(
    Guid Id,
    string Title,
    string CategoryName,
    decimal Price,
    int StockQuantity,
    string PrimaryImageUrl,
    DateTime CreatedAt);

public record SellerProductFilterOption(Guid Id, string Name);
