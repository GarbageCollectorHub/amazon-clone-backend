using AMZN.Extensions;
using AMZN.Models.Discounts;
using AMZN.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[Authorize]
[AutoValidateAntiforgeryToken]
[Route("Admin/Discounts")]
public sealed class AdminDiscountsController(SellerDiscountService discounts) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(DiscountStatus status, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        return View(await discounts.ListAsync(sellerId, status, ct));
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        var form = new SellerDiscountForm { Starts = DateOnly.FromDateTime(DateTime.UtcNow) };
        return View("Editor", await discounts.EditorAsync(sellerId, null, form, ct));
    }

    [HttpPost("Create")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] SellerDiscountForm form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        return await SaveAsync(sellerId, null, form, ct);
    }

    [HttpGet("{id:guid}/Edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        var discount = await discounts.FindAsync(sellerId, id, ct);

        if (discount is null)
            return NotFound();

        if (discount.Status != DiscountStatus.Scheduled)
            return RedirectToAction(nameof(Details), new { id });

        var form = await discounts.EditFormAsync(sellerId, id, ct);

        return form is null ? NotFound() : View("Editor", await discounts.EditorAsync(sellerId, id, form, ct));
    }

    [HttpPost("{id:guid}/Edit")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public async Task<IActionResult> Edit(Guid id, [Bind(Prefix = "Form")] SellerDiscountForm form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        var discount = await discounts.FindAsync(sellerId, id, ct);

        if (discount is null)
            return NotFound();

        if (discount.Status != DiscountStatus.Scheduled)
            return RedirectToAction(nameof(Details), new { id });

        return await SaveAsync(sellerId, id, form, ct);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        var row = await discounts.FindAsync(sellerId, id, ct);

        return row is null ? NotFound() : View(row);
    }

    [HttpPost("{id:guid}/End")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public async Task<IActionResult> End(Guid id, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid sellerId)
            return Forbid();

        if (await discounts.FindAsync(sellerId, id, ct) is null)
            return NotFound();

        bool ended = await discounts.EndAsync(sellerId, id, ct);
        TempData[ended ? "Success" : "Error"] = ended ? "Discount ended." : "This discount is no longer active.";

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SaveAsync(Guid sellerId, Guid? id, SellerDiscountForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var error = await discounts.SaveAsync(sellerId, id, form, ct);
            if (error is null)
            {
                TempData["Success"] = id.HasValue ? "Discount updated." : "Discount created.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(error.Value.Key.Length == 0 ? "" : $"Form.{error.Value.Key}", error.Value.Message);
        }

        return View("Editor", await discounts.EditorAsync(sellerId, id, form, ct));
    }
}
