using AMZN.Data.Entities;
using AMZN.Models.Brands;
using AMZN.Repositories.Brands;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Services.BrandService;

public class BrandService(IBrandRepository brands)
{
    private const string Duplicate = "A brand with this name already exists.";
    private const string InUse = "You can't delete a brand that has products.";

    public Task<BrandList> ListAsync(BrandFilter filter, CancellationToken ct)
    {
        return brands.ListAsync(filter, ct);
    }

    public Task<BrandProducts> ProductsAsync(Guid id, int page, CancellationToken ct)
    {
        return brands.ProductsAsync(id, page, ct);
    }

    public async Task<string?> SaveAsync(Guid? id, string name, CancellationToken ct)
    {
        name = name.Trim();
        if (name.Length == 0)
            return "Name is required.";
        if (await brands.ExistsByNameAsync(name, id, ct))
            return Duplicate;

        if (id.HasValue)
        {
            var brand = await brands.GetByIdAsync(id.Value, ct);
            if (brand == null)
                return "This brand no longer exists.";
            brand.Name = name;
        }
        else
        {
            brands.Add(new Brand { Name = name });
        }

        // Другой администратор мог сохранить такое же имя после проверки.
        try
        {
            await brands.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return "This brand no longer exists.";
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Duplicate;
        }
    }

    public async Task<string?> DeleteAsync(Guid id, CancellationToken ct)
    {
        var brand = await brands.GetByIdAsync(id, ct);
        if (brand == null)
            return null;
        if (await brands.IsUsedByAnyProductAsync(id, ct))
            return InUse;

        brands.Remove(brand);
        try
        {
            await brands.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            // Товар мог появиться между проверкой и удалением.
            return InUse;
        }
    }
}
