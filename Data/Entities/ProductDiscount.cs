namespace AMZN.Data.Entities;

public class ProductDiscount
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public Guid DiscountId { get; set; }
    
    public Product Product { get; set; } = null!;
    public Discount Discount { get; set; } = null!;
}