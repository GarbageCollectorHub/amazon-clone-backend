using AMZN.Data.Entities;

namespace AMZN.Repositories.Products.Queries;

public sealed record SellerDiscountRule
{
    public required Guid SellerId { get; init; }
    public required Guid? ProductId { get; init; }
    public required Guid? CategoryId { get; init; }
    public required int DiscountPercent { get; init; }
    public required DateTime StartUtc { get; init; }
    public required DateTime EndUtc { get; init; }
}

public static class ProductPriceQuery
{
    public static IQueryable<PricedProduct> WithFinalPrice(this IQueryable<Product> products,
        IQueryable<Discount> discounts, DateTime nowUtc)
    {
        return products.WithFinalPrice(discounts.SelectSellerDiscountRules(), nowUtc);
    }

    public static IQueryable<SellerDiscountRule> SelectSellerDiscountRules(this IQueryable<Discount> discounts)
    {
        return discounts.Where(discount => discount.SellerId != null).Select(discount => new SellerDiscountRule
        {
            SellerId = discount.SellerId!.Value,
            ProductId = discount.ProductId,
            CategoryId = discount.CategoryId,
            DiscountPercent = discount.DiscountPercent,
            StartUtc = discount.StartDate,
            EndUtc = discount.EndDate
        });
    }

    public static IQueryable<PricedProduct> WithFinalPrice(this IQueryable<Product> products,
        IQueryable<SellerDiscountRule> discounts, DateTime nowUtc)
    {
        // Категория общая для всех магазинов. Скидка продавца не меняет цены других продавцов.
        return from product in products
               // Если одновременно подходят скидки на товар и категорию, проценты не складываем.
               let percent = discounts.Where(d => d.SellerId == product.SellerId
                   && (d.ProductId == product.Id || d.CategoryId == product.CategoryId)
                   && d.StartUtc <= nowUtc && nowUtc < d.EndUtc)
                   .Max(d => (int?)d.DiscountPercent) ?? 0
               select new PricedProduct
               {
                   Product = product,
                   // После умножения цена уже в центах. Полцента округляем вверх одинаково в SQL и .NET.
                   FinalPrice = Math.Floor(product.Price * (100 - percent) + 0.5m) / 100m
               };
    }
}

public sealed class PricedProduct
{
    public required Product Product { get; init; }
    public decimal FinalPrice { get; init; }
}
