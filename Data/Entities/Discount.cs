namespace AMZN.Data.Entities;

public class Discount
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public Guid? SellerId { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? CategoryId { get; set; }

    // Старые скидки без продавца ещё используют название и таблицы связей до переключения расчёта.
    public string? ProductTitle { get; set; }
    public int DiscountPercent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsApplied { get; set; }
}
