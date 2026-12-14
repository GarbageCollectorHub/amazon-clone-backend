using AMZN.Data.Entities;
using AMZN.Repositories.Products.Queries;
using Xunit;

namespace AMZN.Tests.Unit.Products;

public class ProductPriceQueryTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private readonly Product _product = new()
    {
        Id = Guid.NewGuid(), SellerId = Guid.NewGuid(), CategoryId = Guid.NewGuid(),
        Price = 80m
    };

    // В момент начала действуют обе скидки магазина. Из 10% на категорию и 15% на товар
    // берём 15% от цены продажи (80), а не сумму двух скидок.
    [Fact]
    public void OverlappingDiscounts_UseLargestPercentFromSellingPrice()
    {
        Assert.Equal(68m, PriceAt(Start, Rule(10, false), Rule(15, true)));
    }

    // До начала акции и ровно в момент её окончания покупатель платит обычную цену.
    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void OutsideSchedule_KeepsSellingPrice(int hoursAfterStart)
    {
        Assert.Equal(80m, PriceAt(Start.AddHours(hoursAfterStart), Rule(15, true)));
    }

    // Другая категория, другой товар и скидка чужого продавца в той же категории
    // не должны менять цену, даже если все три акции активны.
    [Fact]
    public void UnrelatedDiscounts_KeepSellingPrice()
    {
        Assert.Equal(80m, PriceAt(Start, Rule(10, false) with { SellerId = Guid.NewGuid() },
            Rule(20, false) with { CategoryId = Guid.NewGuid() },
            Rule(30, true) with { ProductId = Guid.NewGuid() }));
    }

    // Цена в половину цента округляется вверх: 50% от 2.01 даёт к оплате 1.01.
    [Fact]
    public void HalfCent_RoundsUp()
    {
        _product.Price = 2.01m;
        Assert.Equal(1.01m, PriceAt(Start, Rule(50, true)));
    }

    private SellerDiscountRule Rule(int percent, bool singleProduct)
    {
        return new SellerDiscountRule
        {
            SellerId = _product.SellerId, ProductId = singleProduct ? _product.Id : null,
            CategoryId = singleProduct ? null : _product.CategoryId,
            DiscountPercent = percent, StartUtc = Start, EndUtc = Start.AddDays(1)
        };
    }

    private decimal PriceAt(DateTime now, params SellerDiscountRule[] rules)
    {
        return new[] { _product }.AsQueryable().WithFinalPrice(rules.AsQueryable(), now).Single().FinalPrice;
    }
}
