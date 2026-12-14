namespace AMZN.Models.Brands;

public enum BrandUsage { All, Used, Unused }

public record BrandFilter(string? Search = null, BrandUsage Usage = BrandUsage.All,
    bool Descending = false, int Page = 1);

public record BrandRow(Guid Id, string Name, int ProductCount);

public record BrandList(BrandFilter Filter, List<BrandRow> Rows, int Total)
{
    public const int PageSize = 10;
    public int Pages => (Total + PageSize - 1) / PageSize;
    public BrandForm Form { get; init; } = new();
    public bool ShowEditor { get; init; }
    public Guid? EditId { get; init; }
}

public record BrandProduct(string Title, string PrimaryImageUrl);

public record BrandProducts(Guid BrandId, List<BrandProduct> Rows, int Page, bool HasNext);
