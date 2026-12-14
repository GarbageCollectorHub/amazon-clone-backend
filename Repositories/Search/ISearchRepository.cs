using AMZN.Data.Entities;
using AMZN.Repositories.Products.Queries;

namespace AMZN.Repositories.Search
{
    public interface ISearchRepository
    {
        Task<List<PricedProduct>> GetProductSuggestionsAsync(string query, int take, CancellationToken ct = default);
        Task<List<Category>> GetCategorySuggestionsAsync(string query, int take, CancellationToken ct = default);
        Task<List<Brand>> GetBrandSuggestionsAsync(string query, int take, CancellationToken ct = default);
    }
}
