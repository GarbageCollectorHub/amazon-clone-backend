using System.ComponentModel.DataAnnotations;
using System.Globalization;
using AMZN.Shared.Limits;

namespace AMZN.Models.Discounts;

public enum DiscountStatus { All, Active, Scheduled, Ended }

public sealed class DiscountRow
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public required string Target { get; init; }
    public bool IsProduct { get; init; }
    public int Percent { get; init; }
    public DateTime StartUtc { get; init; }
    public DateTime EndUtc { get; init; }
    public DiscountStatus Status { get; init; }
    public string? Description { get; init; }

    public string Period
    {
        get
        {
            // UTC midnight is an exclusive end; show the last day the discount actually runs.
            var lastDay = EndUtc.AddTicks(-1);
            var culture = CultureInfo.InvariantCulture;
            if (StartUtc.Year != lastDay.Year)
                return $"{StartUtc.ToString("MMM d, yyyy", culture)} – {lastDay.ToString("MMM d, yyyy", culture)}";

            string lastDayFormat = StartUtc.Month == lastDay.Month ? "d, yyyy" : "MMM d, yyyy";
            return $"{StartUtc.ToString("MMM d", culture)} – {lastDay.ToString(lastDayFormat, culture)}";
        }
    }
}

public sealed record DiscountList(DiscountStatus Filter, IReadOnlyList<DiscountRow> Rows,
    IReadOnlyDictionary<DiscountStatus, int> Counts);

public sealed record DiscountTarget(Guid Id, string Name, decimal? Price = null, int? ProductCount = null);

public sealed class SellerDiscountForm
{
    [Required, StringLength(CatalogLimits.DiscountNameMaxLength, MinimumLength = CatalogLimits.DiscountNameMinLength)]
    public string Name { get; set; } = "";
    [StringLength(CatalogLimits.DiscountDescriptionMaxLength)]
    public string? Description { get; set; }
    public bool ForCategory { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? CategoryId { get; set; }
    [Required, Range(CatalogLimits.DiscountPercentMin, CatalogLimits.DiscountPercentMax)]
    public int? Percent { get; set; }
    [Required]
    public DateOnly? Starts { get; set; }
    [Required]
    public DateOnly? Ends { get; set; }
}

public sealed record DiscountEditor(Guid? Id, SellerDiscountForm Form,
    IReadOnlyList<DiscountTarget> Products, IReadOnlyList<DiscountTarget> Categories);
