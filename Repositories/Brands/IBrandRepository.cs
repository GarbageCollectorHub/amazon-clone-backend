using AMZN.Data.Entities;

namespace AMZN.Repositories.Brands
{
    using AMZN.Models.Brands;
    public interface IBrandRepository
    {
        Task<List<Brand>> GetAllAsync();
        Task<BrandList> ListAsync(BrandFilter filter, CancellationToken ct);
        Task<BrandProducts> ProductsAsync(Guid id, int page, CancellationToken ct);
        Task<Brand?> GetByIdAsync(Guid id, CancellationToken ct = default);
        Task<bool> ExistsByNameAsync(string name, Guid? exceptId, CancellationToken ct);
        void Add(Brand brand);
        void Remove(Brand brand);
        Task<bool> IsUsedByAnyProductAsync(Guid brandId, CancellationToken ct);
        Task<int> SaveChangesAsync(CancellationToken ct);

    }

}
