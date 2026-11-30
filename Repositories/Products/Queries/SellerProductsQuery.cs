namespace AMZN.Repositories.Products.Queries;

public class SellerProductsQuery
{
    public string Search { get; init; } = "";
    public string Sort { get; init; } = "newest";
    public Guid? CategoryId { get; init; }
    public Guid? BrandId { get; init; }
    public SellerStockFilter Stock { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; }
}

public enum SellerStockFilter
{
    All,
    Low,
    Out
}
