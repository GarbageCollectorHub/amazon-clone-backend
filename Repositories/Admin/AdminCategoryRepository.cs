using System.Data;
using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Models.Category;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Repositories.Admin;

public class AdminCategoryRepository
{
    private readonly DataContext _db;

    public AdminCategoryRepository(DataContext db)
    {
        _db = db;
    }

    public Task<List<CatalogRow>> GetRowsAsync(CancellationToken ct)
    {
        return _db.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .ThenBy(category => category.Id)
            .Select(category => new CatalogRow(category.Id, category.ParentId, category.Name, category.ImageUrl,
                category.CreatedAt, category.Products.Count,
                _db.CategoryDiscounts.Any(link => link.CategoryId == category.Id)
                    || _db.Discounts.Any(discount => discount.CategoryId == category.Id)))
            .ToListAsync(ct);
    }

    public Task<List<CategoryParentOption>> GetParentOptionsAsync(CancellationToken ct)
    {
        return _db.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategoryParentOption(category.Id, category.ParentId, category.Name))
            .ToListAsync(ct);
    }

    public Task<Category?> FindAsync(Guid id, CancellationToken ct, bool forUpdate = false)
    {
        var categories = forUpdate ? _db.Categories.AsTracking() : _db.Categories.AsNoTracking();
        return categories.SingleOrDefaultAsync(category => category.Id == id, ct);
    }

    public Task<bool> NameExistsAsync(string name, Guid? currentCategoryId, CancellationToken ct)
    {
        return _db.Categories.AnyAsync(category => category.Name == name && category.Id != currentCategoryId, ct);
    }

    public Task<DeleteDependencies?> GetDeleteDependenciesAsync(Guid id, CancellationToken ct)
    {
        return _db.Categories.AsNoTracking()
            .Where(category => category.Id == id)
            .Select(category => new DeleteDependencies(
                _db.Categories.Any(child => child.ParentId == category.Id),
                category.Products.Any(),
                _db.CategoryDiscounts.Any(link => link.CategoryId == category.Id)
                    || _db.Discounts.Any(discount => discount.CategoryId == category.Id)))
            .SingleOrDefaultAsync(ct);
    }

    public void Add(Category category)
    {
        _db.Categories.Add(category);
    }

    public void Remove(Category category)
    {
        _db.Categories.Remove(category);
    }

    public Task SaveChangesAsync(CancellationToken ct)
    {
        return _db.SaveChangesAsync(ct);
    }

    public async Task<T> WriteAsync<T>(Func<Task<T>> write, CancellationToken ct)
    {
        // Проверка связей и запись идут вместе: параллельные переносы не должны создать цикл,
        // а удаление не должно затронуть категорию, к которой только что добавили связь.
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        T result = await write();
        await transaction.CommitAsync(ct);
        return result;
    }

    public sealed record CatalogRow(Guid Id, Guid? ParentId, string Name, string? ImageUrl, DateTime CreatedAt,
        int DirectProductCount, bool HasDiscounts);

    public sealed record DeleteDependencies(bool HasChildren, bool HasProducts, bool HasDiscounts);
}
