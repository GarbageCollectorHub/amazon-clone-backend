using AMZN.Data.Entities;

namespace AMZN.Repositories.Discounts;

public interface IDiscountRepository
{
    Task<bool> NameExistsAsync(string name);

    Task AddProductDiscountAsync(Discount discount);
    Task AddCategoryDiscountAsync(Discount discount);
    Task ApplyDiscountAsync(Discount discount);
    Task RemoveDiscountAsync(Discount discount);
    Task<List<Discount>> GetAppliedDiscountsOutsideScheduleAsync(DateTime now);
    Task<List<Discount>> GetActiveDiscountsAsync(DateTime now, bool includeApplied);
}
