using AMZN.DTOs.Account;
using AMZN.Extensions;
using AMZN.Models.User;
using AMZN.Security.Tokens;
using AMZN.Services.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Admin/Profile")]
public sealed class AdminProfileController(
    AccountService accounts,
    IJwtService jwt) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        return await ShowProfileAsync(userId, ct);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(
        [FromForm(Name = nameof(ProfilePage.Form))] UpdateProfileRequestDto form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        if (!ModelState.IsValid)
            return await ShowProfileAsync(userId, ct, form);

        var profile = await accounts.UpdateProfileAsync(userId, form, ct);
        if (profile is null)
            return SessionExpired();

        Response.UpdateProfileCookie(jwt, profile);

        TempData["Success"] = "Changes saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Email")]
    [EnableRateLimiting(RateLimitingExtensions.AccountApiPolicy)]
    public async Task<IActionResult> ChangeEmail(
        [FromForm(Name = nameof(ProfilePage.Email))] ChangeEmailRequestDto form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        if (!ModelState.IsValid)
            return await ShowProfileAsync(userId, ct);

        var result = await accounts.ChangeEmailAsync(userId, form, ct);
        if (result == AccountChangeResult.Success)
            return SignOutAfterChange("Email changed. Please sign in again.");

        return await ShowChangeErrorAsync(userId, result, nameof(ProfilePage.Email), nameof(form.NewEmail), ct);
    }

    [HttpPost("Password")]
    [EnableRateLimiting(RateLimitingExtensions.AccountApiPolicy)]
    public async Task<IActionResult> ChangePassword(
        [FromForm(Name = nameof(ProfilePage.Password))] ChangePasswordRequestDto form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        if (!ModelState.IsValid)
            return await ShowProfileAsync(userId, ct);

        var result = await accounts.ChangePasswordAsync(userId, form, ct);
        if (result == AccountChangeResult.Success)
            return SignOutAfterChange("Password changed. Please sign in again.");

        return await ShowChangeErrorAsync(userId, result, nameof(ProfilePage.Password), nameof(form.NewPassword), ct);
    }

    private async Task<IActionResult> ShowChangeErrorAsync(Guid userId, AccountChangeResult result,
        string prefix, string field, CancellationToken ct)
    {
        if (result == AccountChangeResult.UserNotFound)
            return SessionExpired();

        // Поле CurrentPassword есть в двух формах. По ключу Email.CurrentPassword
        // или Password.CurrentPassword страница определяет, в каком окне показать ошибку.
        if (result == AccountChangeResult.IncorrectPassword)
            field = nameof(ChangePasswordRequestDto.CurrentPassword);

        ModelState.AddModelError($"{prefix}.{field}", result.GetErrorMessage());
        return await ShowProfileAsync(userId, ct);
    }

    private async Task<IActionResult> ShowProfileAsync(Guid userId, CancellationToken ct, UpdateProfileRequestDto? form = null)
    {
        var profile = await accounts.GetProfileAsync(userId, ct);
        if (profile is null)
            return SessionExpired();

        return View(nameof(Index), new ProfilePage(profile, form));
    }

    private IActionResult SignOutAfterChange(string message)
    {
        Response.DeleteSessionCookies();
        TempData["Success"] = message;
        return RedirectToAction("Index", "Home");
    }

    private IActionResult SessionExpired()
    {
        // После удаления аккаунта JWT может ещё действовать. Не возвращаем пользователя
        // в кабинет с теми же cookie при следующем открытии главной страницы.
        Response.DeleteSessionCookies();
        return Unauthorized();
    }
}
