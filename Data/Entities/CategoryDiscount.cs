namespace AMZN.Data.Entities;

public class CategoryDiscount
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public Guid DiscountId { get; set; }
    public Category Category { get; set; } = null!;
    public Discount Discount { get; set; } = null!;
}