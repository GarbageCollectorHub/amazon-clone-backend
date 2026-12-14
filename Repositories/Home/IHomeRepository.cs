using AMZN.Data.Entities;
using AMZN.DTOs.Home;
using AMZN.Repositories.Products.Queries;

namespace AMZN.Repositories.Home
{
    public interface IHomeRepository
    {
        Task<List<Category>> GetAllCategoriesAsync(CancellationToken ct = default);
        Task<List<CategoryProductCountsDto>> GetCategoryProductCountsAsync(decimal minRating, CancellationToken ct = default);

        Task<List<PricedProduct>> GetTopRatedProductsForCategoriesAsync(List<Guid> categoryIds, decimal minRating, int take, CancellationToken ct = default);

        Task<List<PricedProduct>> GetTopRatedProductsAsync(decimal minRating, int take, CancellationToken ct = default);

        Task<List<PricedProduct>> GetTopRatedProductsUnderPriceAsync(decimal maxPrice, decimal minRating, int take, CancellationToken ct = default);

        Task<List<PricedProduct>> GetProductsByIdsAsync(List<Guid> productIds, CancellationToken ct = default);
    }
}
