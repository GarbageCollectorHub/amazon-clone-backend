using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Models.Brands;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Brands
{
    public class BrandRepository : IBrandRepository
    {
        private readonly DataContext _db;
        public BrandRepository(DataContext db ) 
        {
            _db = db;
        }


        public Task<List<Brand>> GetAllAsync()
        {
            return _db.Brands
                .AsNoTracking()
                .OrderBy(x => x.Name)
                .ToListAsync();
        }

        public async Task<BrandList> ListAsync(BrandFilter filter, CancellationToken ct)
        {
            var query = _db.Brands.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(filter.Search))
                query = query.Where(b => b.Name.Contains(filter.Search.Trim()));

            if (filter.Usage == BrandUsage.Used)
                query = query.Where(b => b.Products.Any());
            else if (filter.Usage == BrandUsage.Unused)
                query = query.Where(b => !b.Products.Any());

            int total = await query.CountAsync(ct);
            // После удаления последнего бренда на странице возвращаемся на предыдущую.
            int pages = (total + BrandList.PageSize - 1) / BrandList.PageSize;
            int page = Math.Clamp(filter.Page, 1, Math.Max(1, pages));
            var ordered = filter.Descending ? query.OrderByDescending(b => b.Name) : query.OrderBy(b => b.Name);
            var rows = await ordered.Skip((page - 1) * BrandList.PageSize).Take(BrandList.PageSize)
                .Select(b => new BrandRow(b.Id, b.Name, b.Products.Count))
                .ToListAsync(ct);
            return new BrandList(filter with { Page = page }, rows, total);
        }

        public async Task<BrandProducts> ProductsAsync(Guid id, int page, CancellationToken ct)
        {
            const int size = 10;
            page = Math.Clamp(page, 1, int.MaxValue / size);
            var rows = await _db.Products.Where(p => p.BrandId == id)
                .OrderBy(p => p.Title).ThenBy(p => p.Id)
                .Skip((page - 1) * size).Take(size + 1)
                .Select(p => new BrandProduct(p.Title, p.PrimaryImageUrl))
                .ToListAsync(ct);
            bool hasNext = rows.Count > size;
            if (hasNext)
                rows.RemoveAt(size);
            return new BrandProducts(id, rows, page, hasNext);
        }

        public Task<Brand?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            return _db.Brands.FirstOrDefaultAsync(x => x.Id == id, ct);
        }

        public Task<bool> ExistsByNameAsync(string name, Guid? exceptId, CancellationToken ct)
        {
            return _db.Brands.AnyAsync(x => x.Name == name && x.Id != exceptId, ct);
        }

        public void Add(Brand brand)
        {
            _db.Brands.Add(brand);
        }

        public void Remove(Brand brand)
        {
            _db.Brands.Remove(brand);
        }

        public Task<bool> IsUsedByAnyProductAsync(Guid brandId, CancellationToken ct)
        {
            return _db.Products.AnyAsync(p => p.BrandId == brandId, ct);
        }

        public Task<int> SaveChangesAsync(CancellationToken ct)
        {
            return _db.SaveChangesAsync(ct);
        }

    }


}
