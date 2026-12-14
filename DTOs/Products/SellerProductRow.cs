namespace AMZN.DTOs.Products;

public record SellerProductRow(
    Guid Id,
    string Title,
    string CategoryName,
    decimal Price,
    int StockQuantity,
    string PrimaryImageUrl,
    DateTime CreatedAt);

public record SellerProductFilterOption(Guid Id, string Name);
