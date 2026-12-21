using AMZN.Data;
using AMZN.Data.Entities;
using AMZN.Models.Discounts;
using Microsoft.EntityFrameworkCore;

namespace AMZN.Services.Admin;

public sealed class SellerDiscountService(DataContext db, TimeProvider clock)
{
    private IQueryable<Discount> Owned(Guid sellerId)
    {
        return db.Discounts.Where(discount => discount.SellerId == sellerId);
    }

    public async Task<DiscountList> ListAsync(Guid sellerId, DiscountStatus filter, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var discounts = Rows(Owned(sellerId).AsNoTracking(), now);
        Dictionary<DiscountStatus, int> counts;
        List<DiscountRow> rows;
        if (filter == DiscountStatus.All)
        {
            // На вкладке All уже есть все строки продавца, второй запрос за счётчиками не нужен.
            rows = await discounts.ToListAsync(ct);
            counts = rows.CountBy(d => d.Status).ToDictionary();
        }
        else
        {
            counts = await discounts.GroupBy(d => d.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Status, g => g.Count, ct);
            rows = await discounts.Where(d => d.Status == filter).ToListAsync(ct);
        }

        counts[DiscountStatus.All] = counts.Values.Sum();
        return new DiscountList(filter, rows, counts);
    }

    public Task<DiscountRow?> FindAsync(Guid sellerId, Guid id, CancellationToken ct)
    {
        return Rows(Owned(sellerId).AsNoTracking().Where(d => d.Id == id), clock.GetUtcNow().UtcDateTime)
            .SingleOrDefaultAsync(ct);
    }

    private IQueryable<DiscountRow> Rows(IQueryable<Discount> discounts, DateTime now)
    {
        // Одна граница времени и одно правило статуса для счётчиков, фильтра и самих строк.
        return discounts.Select(d => new
            {
                Discount = d,
                Status = d.StartDate > now ? DiscountStatus.Scheduled :
                    d.EndDate <= now ? DiscountStatus.Ended : DiscountStatus.Active
            })
            .OrderBy(item => item.Status).ThenByDescending(item => item.Discount.CreatedAt).ThenBy(item => item.Discount.Id)
            .Select(item => new DiscountRow
            {
                Id = item.Discount.Id,
                Name = item.Discount.Name,
                Target = item.Discount.ProductId.HasValue
                    ? db.Products.Where(p => p.Id == item.Discount.ProductId).Select(p => p.Title).First()
                    : db.Categories.Where(c => c.Id == item.Discount.CategoryId).Select(c => c.Name).First(),
                IsProduct = item.Discount.ProductId.HasValue,
                Percent = item.Discount.DiscountPercent,
                StartUtc = item.Discount.StartDate,
                EndUtc = item.Discount.EndDate,
                Status = item.Status,
                Description = item.Discount.Description
            });
    }

    public async Task<DiscountEditor> EditorAsync(Guid sellerId, Guid? id, SellerDiscountForm form, CancellationToken ct)
    {
        var products = db.Products.AsNoTracking().Where(p => p.SellerId == sellerId);
        var productOptions = await products.OrderBy(p => p.Title).ThenBy(p => p.Id)
            .Select(p => new DiscountTarget(p.Id, p.Title, p.Price, null)).ToListAsync(ct);
        var categoryOptions = await db.Categories.AsNoTracking()
            .Where(c => products.Any(p => p.CategoryId == c.Id))
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Select(c => new DiscountTarget(c.Id,
                c.ParentCategory == null ? c.Name : c.ParentCategory.Name + " → " + c.Name,
                null, products.Count(p => p.CategoryId == c.Id))).ToListAsync(ct);
        return new DiscountEditor(id, form, productOptions, categoryOptions);
    }

    public async Task<SellerDiscountForm?> EditFormAsync(Guid sellerId, Guid id, CancellationToken ct)
    {
        var discount = await Owned(sellerId).AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, ct);
        if (discount is null)
            return null;

        return new SellerDiscountForm
        {
            Name = discount.Name, Description = discount.Description, Percent = discount.DiscountPercent,
            ForCategory = discount.CategoryId.HasValue, ProductId = discount.ProductId, CategoryId = discount.CategoryId,
            Starts = DateOnly.FromDateTime(discount.StartDate), Ends = DateOnly.FromDateTime(discount.EndDate.AddTicks(-1))
        };
    }

    public async Task<(string Key, string Message)?> SaveAsync(Guid sellerId, Guid? id, SellerDiscountForm form, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (id is Guid existingId
            && !await Owned(sellerId).AnyAsync(d => d.Id == existingId && d.StartDate > now, ct))
            return ("", "This discount can no longer be edited.");

        if (form.Starts is not DateOnly starts || starts < DateOnly.FromDateTime(now))
            return (nameof(form.Starts), "Choose today or a later date.");
        if (form.Ends is not DateOnly ends || ends < starts || ends == DateOnly.MaxValue)
            return (nameof(form.Ends), "Choose the start date or a later date.");
        if (form.Percent is not int percent || percent < Shared.Limits.CatalogLimits.DiscountPercentMin
            || percent > Shared.Limits.CatalogLimits.DiscountPercentMax)
            return (nameof(form.Percent), "Enter a valid discount.");

        Guid? productId = form.ForCategory ? null : form.ProductId;
        Guid? categoryId = form.ForCategory ? form.CategoryId : null;
        var products = db.Products.Where(p => p.SellerId == sellerId);
        if (form.ForCategory && (categoryId == null || !await products.AnyAsync(p => p.CategoryId == categoryId, ct)))
            return (nameof(form.CategoryId), "Choose a category with your products.");
        if (!form.ForCategory && (productId == null || !await products.AnyAsync(p => p.Id == productId, ct)))
            return (nameof(form.ProductId), "Choose one of your products.");

        var start = starts.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        // The chosen last day is included: midnight on the next UTC day ends the discount.
        var end = ends.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        string name = form.Name.Trim();
        string? description = form.Description?.Trim();
        if (id is Guid discountId)
        {
            var updatedAt = clock.GetUtcNow().UtcDateTime;
            // Check the start again in the UPDATE so a stale form cannot edit an active discount.
            int updated = await Owned(sellerId).Where(d => d.Id == discountId && d.StartDate > updatedAt)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(d => d.Name, name).SetProperty(d => d.Description, description)
                    .SetProperty(d => d.ProductId, productId).SetProperty(d => d.CategoryId, categoryId)
                    .SetProperty(d => d.DiscountPercent, percent)
                    .SetProperty(d => d.StartDate, start).SetProperty(d => d.EndDate, end), ct);
            return updated == 1 ? null : ("", "This discount can no longer be edited.");
        }

        db.Discounts.Add(new Discount
        {
            Name = name, Description = description, SellerId = sellerId, ProductId = productId, CategoryId = categoryId,
            DiscountPercent = percent, StartDate = start, EndDate = end, CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<bool> EndAsync(Guid sellerId, Guid id, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        int updated = await Owned(sellerId).Where(d => d.Id == id && d.StartDate < now && now < d.EndDate)
            .ExecuteUpdateAsync(setters => setters.SetProperty(d => d.EndDate, now), ct);
        return updated == 1;
    }
}
