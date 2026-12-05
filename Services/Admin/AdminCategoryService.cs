using AMZN.Models.Category;
using AMZN.Repositories.Admin;
using AMZN.Services.Storage.Cloud;
using AMZN.Shared.Limits;
using Microsoft.Data.SqlClient;
using CategoryEntity = AMZN.Data.Entities.Category;

namespace AMZN.Services.Admin;

public class AdminCategoryService
{
    private readonly AdminCategoryRepository _categories;
    private readonly ICloudStorageService _storage;
    private readonly ILogger<AdminCategoryService> _logger;

    public AdminCategoryService(AdminCategoryRepository categories, ICloudStorageService storage,
        ILogger<AdminCategoryService> logger)
    {
        _categories = categories;
        _storage = storage;
        _logger = logger;
    }

    public async Task<IReadOnlyList<CategoryTreeRow>> GetTreeAsync(CancellationToken ct)
    {
        var categories = await _categories.GetRowsAsync(ct);
        var childrenByParent = categories.ToLookup(category => category.ParentId);
        List<CategoryTreeRow> rows = new(categories.Count);
        HashSet<Guid> visited = new();

        foreach (var root in childrenByParent[null])
            AddBranch(root, null, []);

        // Старые данные с повреждённой иерархией не скрываем: админ сможет исправить их из списка.
        foreach (var category in categories)
        {
            if (!visited.Contains(category.Id))
                AddBranch(category, null, []);
        }

        return rows;

        int AddBranch(AdminCategoryRepository.CatalogRow category, Guid? displayParentId, bool[] branchLines)
        {
            visited.Add(category.Id);
            var allChildren = childrenByParent[category.Id];
            var children = allChildren.Where(child => !visited.Contains(child.Id)).ToList();
            int index = rows.Count;
            string? deleteBlock = GetDeleteBlockReason(allChildren.Any(), category.DirectProductCount > 0, category.HasPromotions);
            rows.Add(new CategoryTreeRow(category.Id, displayParentId, category.Name, category.ImageUrl, category.CreatedAt,
                category.DirectProductCount, children.Count > 0, branchLines, deleteBlock));

            // В колонке Products для родителя показываем сумму по всей ветке, но сами товары не загружаем.
            int productCount = category.DirectProductCount;
            for (int i = 0; i < children.Count; i++)
                productCount += AddBranch(children[i], category.Id, [.. branchLines, i < children.Count - 1]);

            rows[index] = rows[index] with { ProductCount = productCount };
            return productCount;
        }
    }

    public async Task<CategoryEditorViewModel?> GetEditorAsync(Guid? categoryId, CancellationToken ct)
    {
        CategoryEntity? category = null;
        if (categoryId.HasValue)
        {
            category = await _categories.FindAsync(categoryId.Value, ct);
            if (category == null)
                return null;
        }

        var options = await _categories.GetParentOptionsAsync(ct);
        if (category != null)
        {
            var childrenByParent = options.ToLookup(option => option.ParentId);
            HashSet<Guid> excluded = new();
            Stack<Guid> branch = new();
            branch.Push(category.Id);
            while (branch.TryPop(out var id))
            {
                if (!excluded.Add(id))
                    continue;

                foreach (var child in childrenByParent[id])
                    branch.Push(child.Id);
            }

            options.RemoveAll(option => excluded.Contains(option.Id));
        }

        return new CategoryEditorViewModel
        {
            CategoryId = category?.Id,
            CurrentImageUrl = category?.ImageUrl,
            Parents = options,
            Form = category == null ? new CategoryCreateFormModel() : new CategoryFormModel
            {
                Name = category.Name,
                ParentId = category.ParentId,
                Description = category.Description
            }
        };
    }

    public async Task<CategorySaveResult> SaveAsync(Guid? categoryId, CategoryFormModel form, CancellationToken ct)
    {
        string name = form.Name.Trim();
        string description = form.Description.Trim();
        if (name.Length < CatalogLimits.CategoryNameMinLength)
            return FieldError(nameof(form.Name), $"Name must be at least {CatalogLimits.CategoryNameMinLength} characters");
        if (description.Length < CatalogLimits.CategoryDescriptionMinLength)
            return FieldError(nameof(form.Description), $"Description must be at least {CatalogLimits.CategoryDescriptionMinLength} characters");
        if (categoryId == null && form.Image == null)
            return FieldError(nameof(form.Image), "Image is required");

        string? newImageUrl = null;
        if (form.Image != null)
        {
            // Не расходуем квоту Blob на уже невалидную форму и не держим транзакцию во время загрузки.
            if (categoryId is Guid editId && await _categories.FindAsync(editId, ct) == null)
                return new CategorySaveResult { NotFound = true };

            var validation = await ValidateAsync(categoryId, name, form.ParentId, ct);
            if (validation.Count > 0)
                return new CategorySaveResult { FieldErrors = validation };

            try
            {
                newImageUrl = await _storage.SaveImageAsync(form.Image, ct);
            }
            catch (InvalidOperationException exception)
            {
                return FieldError(nameof(form.Image), exception.Message);
            }
        }

        bool coverMayBeSaved = false;
        try
        {
            return await _categories.WriteAsync(async () =>
            {
                CategoryEntity? category = null;
                if (categoryId.HasValue)
                {
                    category = await _categories.FindAsync(categoryId.Value, ct, forUpdate: true);
                    if (category == null)
                        return new CategorySaveResult { NotFound = true };
                }

                // После загрузки проверяем снова: за это время могли занять имя или переместить ветку.
                var validation = await ValidateAsync(categoryId, name, form.ParentId, ct);
                if (validation.Count > 0)
                    return new CategorySaveResult { FieldErrors = validation };

                if (category == null)
                {
                    category = new CategoryEntity { Id = Guid.NewGuid(), ImageUrl = newImageUrl! };
                    _categories.Add(category);
                }
                else
                {
                    category.UpdatedAt = DateTime.UtcNow;
                    if (newImageUrl != null)
                        category.ImageUrl = newImageUrl;
                }

                category.Name = name;
                category.Description = description;
                category.ParentId = form.ParentId;
                await _categories.SaveChangesAsync(ct);

                // Дальше начинается commit. Если связь с БД прервётся, запись уже могла сохраниться.
                coverMayBeSaved = true;
                return new CategorySaveResult();
            }, ct);
        }
        catch (Exception exception) when (IsCatalogWriteConflict(exception))
        {
            return new CategorySaveResult { FormError = "The catalog changed while you were editing. Try again." };
        }
        finally
        {
            if (newImageUrl != null && !coverMayBeSaved)
                await RemoveUnusedCoverAsync(newImageUrl);
        }
    }

    private async Task RemoveUnusedCoverAsync(string coverUrl)
    {
        try
        {
            // Запрос мог быть отменён, но неиспользуемый файл всё равно нужно убрать.
            await _storage.DeleteFileByUrlAsync(coverUrl, CancellationToken.None);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Could not remove the unused category upload");
        }
    }

    public async Task<string?> DeleteAsync(Guid id, CancellationToken ct)
    {
        try
        {
            return await _categories.WriteAsync<string?>(async () =>
            {
                var dependencies = await _categories.GetDeleteDependenciesAsync(id, ct);
                if (dependencies == null)
                    return "This category no longer exists.";

                string? blockReason = GetDeleteBlockReason(dependencies.HasChildren, dependencies.HasProducts,
                    dependencies.HasPromotions);
                if (blockReason != null)
                    return blockReason;

                var category = await _categories.FindAsync(id, ct, forUpdate: true);
                if (category == null)
                    return "This category no longer exists.";

                _categories.Remove(category);
                await _categories.SaveChangesAsync(ct);
                return null;
            }, ct);
        }
        catch (Exception exception) when (IsCatalogWriteConflict(exception))
        {
            return "The catalog changed. Refresh the page and try again.";
        }
    }

    private async Task<Dictionary<string, string>> ValidateAsync(Guid? categoryId, string name, Guid? parentId,
        CancellationToken ct)
    {
        Dictionary<string, string> errors = new();
        if (await _categories.NameExistsAsync(name, categoryId, ct))
            errors.Add(nameof(CategoryFormModel.Name), "Name already taken");

        if (parentId == null)
            return errors;

        var options = await _categories.GetParentOptionsAsync(ct);
        var optionsById = options.ToDictionary(option => option.Id);
        HashSet<Guid> visited = new();

        // Идём от выбранного родителя к корню, чтобы не перенести категорию внутрь её же ветки.
        while (parentId is Guid id)
        {
            if (id == categoryId || !visited.Add(id))
            {
                errors.Add(nameof(CategoryFormModel.ParentId), "Choose a parent outside this category's branch");
                break;
            }

            if (!optionsById.TryGetValue(id, out var parent))
            {
                errors.Add(nameof(CategoryFormModel.ParentId), "Parent category does not exist");
                break;
            }

            parentId = parent.ParentId;
        }

        return errors;
    }

    private static CategorySaveResult FieldError(string field, string message)
    {
        return new CategorySaveResult { FieldErrors = new Dictionary<string, string> { [field] = message } };
    }

    private static string? GetDeleteBlockReason(bool hasChildren, bool hasProducts, bool hasPromotions)
    {
        if (hasChildren)
            return "Move or remove the subcategories before deleting this category.";
        if (hasProducts)
            return "Move the products to another category before deleting this category.";
        if (hasPromotions)
            return "This category cannot be deleted because it is linked to a promotion.";

        return null;
    }

    private static bool IsCatalogWriteConflict(Exception exception)
    {
        // EF может обернуть взаимную блокировку сначала в DbUpdateException, а затем в InvalidOperationException.
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is SqlException { Number: 2601 or 2627 or 547 or 1205 })
                return true;
        }

        return false;
    }
}
