using AMZN.Extensions;
using AMZN.Models.Brands;
using AMZN.Services.BrandService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[Authorize(Roles = "Admin")]
[Route("Admin/Brands")]
[AutoValidateAntiforgeryToken]
public class AdminBrandsController(BrandService service) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] BrandFilter filter, CancellationToken ct)
    {
        var list = await service.ListAsync(filter, ct);
        return View(list with { ShowEditor = Request.Query["create"] == "true" });
    }

    [HttpGet("Products/{id:guid}")]
    public async Task<IActionResult> Products(Guid id, int page, CancellationToken ct)
    {
        return PartialView("_Products", await service.ProductsAsync(id, page, ct));
    }

    [HttpGet("Create")]
    public IActionResult Create()
    {
        return RedirectToAction(nameof(Index), new { create = true });
    }

    [HttpPost("Create")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public Task<IActionResult> Create([FromQuery] BrandFilter filter, [FromForm] BrandForm form, CancellationToken ct)
    {
        return SaveAsync(null, filter, form, ct);
    }

    [HttpPost("Edit/{id:guid}")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public Task<IActionResult> Edit(Guid id, [FromQuery] BrandFilter filter, [FromForm] BrandForm form, CancellationToken ct)
    {
        return SaveAsync(id, filter, form, ct);
    }

    private async Task<IActionResult> SaveAsync(Guid? id, BrandFilter filter, BrandForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var error = await service.SaveAsync(id, form.Name, ct);
            if (error == null)
                return RedirectToAction(nameof(Index), filter);

            ModelState.AddModelError(nameof(form.Name), error);
        }

        var list = await service.ListAsync(filter, ct);
        return View(nameof(Index), list with { Form = form, ShowEditor = true, EditId = id });
    }

    [HttpPost("Delete/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromQuery] BrandFilter filter, CancellationToken ct)
    {
        var error = await service.DeleteAsync(id, ct);
        if (error != null)
            TempData["Error"] = error;
        return RedirectToAction(nameof(Index), filter);
    }
}
