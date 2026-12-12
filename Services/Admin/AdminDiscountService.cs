using AMZN.Data.Entities;
using AMZN.Models.Discounts;
using AMZN.Repositories.Discounts;
using AMZN.Repositories.Categories;
using AMZN.Repositories.Products;
using AMZN.Shared.Transactions;

namespace AMZN.Services.Admin;

public class AdminDiscountService
{
    private readonly IDiscountRepository _discounts;
    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categories;
    private readonly ITransactionManager _transactionManager;
    public AdminDiscountService(
        IDiscountRepository discounts,
        IProductRepository products,
        ICategoryRepository categories,
        ITransactionManager transactionManager)
    {
        _discounts = discounts;
        _products = products;
        _categories = categories;
        _transactionManager = transactionManager;
    }

    public async Task<Dictionary<string, string>> AddDiscountAsync(DiscountFormModel formModel)
    {
        string name = formModel.Name.Trim();
        string target = formModel.ProductTitle.Trim();
        Dictionary<string, string> errors = new();
        if (await _discounts.NameExistsAsync(name))
            errors.Add(nameof(formModel.Name), "Name already taken");
        if (formModel.ApplyTo == "product" && !await _products.TitleExistsAsync(target))
            errors.Add(nameof(formModel.ProductTitle), "Product does not exist");
        if (formModel.ApplyTo == "category" && !await _categories.NameExistsAsync(target))
            errors.Add(nameof(formModel.ProductTitle), "Category does not exist");
        if (errors.Count > 0)
            return errors;

        Discount discount = new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = formModel.Description?.Trim(),
            ProductTitle = target,
            DiscountPercent = formModel.DiscountPercent.GetValueOrDefault(),
            StartDate = formModel.StartDate.GetValueOrDefault(),
            EndDate = formModel.EndDate.GetValueOrDefault(),
            CreatedAt = DateTime.UtcNow,
        };
        await _transactionManager.ExecuteAsync(async () =>
        {
            if (formModel.ApplyTo == "product")
                await _discounts.AddProductDiscountAsync(discount);
            else
                await _discounts.AddCategoryDiscountAsync(discount);

            if (IsValid(discount, DateTime.UtcNow))
                await _discounts.ApplyDiscountAsync(discount);
        });
        return errors;
    }

    public Task CheckDiscountsValidityAsync()
    {
        return _transactionManager.ExecuteAsync(async () =>
        {
            DateTime now = DateTime.UtcNow;
            var discountsToRemove = await _discounts.GetAppliedDiscountsOutsideScheduleAsync(now);

            foreach (var discount in discountsToRemove)
                await _discounts.RemoveDiscountAsync(discount);

            // Снятие акции возвращает исходную цену. Применяем активные скидки заново,
            // чтобы сохранить их на товарах, где акции пересекались.
            var discountsToApply = await _discounts.GetActiveDiscountsAsync(now, includeApplied: discountsToRemove.Count > 0);
            foreach (var discount in discountsToApply)
                await _discounts.ApplyDiscountAsync(discount);
        });
    }

    private static bool IsValid(Discount discount, DateTime now)
    {
        return discount.StartDate <= now && now < discount.EndDate;
    }
}
