using AMZN.Extensions;
using AMZN.Models.Category;
using AMZN.Services.Admin;
using AMZN.Shared.Limits;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[Route("Admin/Categories")]
[Authorize(Roles = "Admin")]
[AutoValidateAntiforgeryToken]
public class AdminCategoriesController : Controller
{
    private const string FormPrefix = nameof(CategoryEditorViewModel.Form);
    private readonly AdminCategoryService _adminCategoryService;

    public AdminCategoriesController(AdminCategoryService adminCategoryService)
    {
        _adminCategoryService = adminCategoryService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var categories = await _adminCategoryService.GetTreeAsync(ct);
        return View(categories);
    }

    [HttpGet("Create")]
    public Task<IActionResult> Create(CancellationToken ct)
    {
        return GetEditorViewAsync(categoryId: null, ct: ct);
    }

    [HttpPost("Create")]
    [EnableRateLimiting(RateLimitingExtensions.ImageUploadsPolicy)]
    [RequestSizeLimit(ImageUploadLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageUploadLimits.MaxRequestBytes)]
    public Task<IActionResult> Create([Bind(Prefix = FormPrefix)] CategoryCreateFormModel form, CancellationToken ct)
    {
        return SubmitFormAsync(categoryId: null, form: form, ct: ct);
    }

    [HttpGet("Edit/{id:guid}")]
    public Task<IActionResult> Edit([FromRoute] Guid id, CancellationToken ct)
    {
        return GetEditorViewAsync(id, ct);
    }

    [HttpPost("Edit/{id:guid}")]
    [EnableRateLimiting(RateLimitingExtensions.ImageUploadsPolicy)]
    [RequestSizeLimit(ImageUploadLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = ImageUploadLimits.MaxRequestBytes)]
    public Task<IActionResult> Edit([FromRoute] Guid id, [Bind(Prefix = FormPrefix)] CategoryFormModel form, CancellationToken ct)
    {
        return SubmitFormAsync(id, form, ct);
    }

    [HttpPost("Delete/{id:guid}")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public async Task<IActionResult> Delete([FromRoute] Guid id, CancellationToken ct)
    {
        string? errorMessage = await _adminCategoryService.DeleteAsync(id, ct);
        if (errorMessage == null)
        {
            TempData["Success"] = "Category deleted.";
        }
        else
        {
            TempData["Error"] = errorMessage;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SubmitFormAsync(Guid? categoryId, CategoryFormModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return await GetEditorViewAsync(categoryId, ct, form);
        }

        CategorySaveResult result = await _adminCategoryService.SaveAsync(categoryId, form, ct);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            // Razor ищет ошибку по полному имени поля: например, Form.Name, а не Name.
            foreach (var error in result.FieldErrors)
                ModelState.AddModelError($"{FormPrefix}.{error.Key}", error.Value);

            if (result.FormError != null)
                ModelState.AddModelError(string.Empty, result.FormError);

            return await GetEditorViewAsync(categoryId, ct, form);
        }

        TempData["Success"] = categoryId.HasValue ? "Category updated." : "Category added.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> GetEditorViewAsync(Guid? categoryId, CancellationToken ct,
        CategoryFormModel? submittedForm = null)
    {
        var editor = await _adminCategoryService.GetEditorAsync(categoryId, ct);
        if (editor == null)
        {
            return NotFound();
        }

        if (submittedForm != null)
        {
            editor.Form = submittedForm;
        }

        return View("Editor", editor);
    }
}
