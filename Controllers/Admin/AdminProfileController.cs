using AMZN.DTOs.Account;
using AMZN.Extensions;
using AMZN.Models.User;
using AMZN.Security.Tokens;
using AMZN.Services.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AMZN.Controllers.Admin;

[Authorize]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("Admin/Profile")]
public sealed class AdminProfileController(AccountService accounts, IJwtService jwt) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        return await ShowProfileAsync(userId, null, ct);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(
        [FromForm, Bind(Prefix = "Form")] UpdateProfileRequestDto form, CancellationToken ct)
    {
        if (User.GetUserIdOrNull() is not Guid userId)
            return Forbid();

        if (!ModelState.IsValid)
            return await ShowProfileAsync(userId, form, ct);

        var profile = await accounts.UpdateProfileAsync(userId, form, ct);
        if (profile is null)
            return SessionExpired();

        // Bearer в заголовке имеет приоритет над cookie и может принадлежать другому аккаунту.
        if (string.IsNullOrWhiteSpace(Request.Headers.Authorization) &&
            jwt.UpdateNameClaims(User, profile.FirstName, profile.LastName) is { } access)
            Response.SetAccessTokenCookie(access.token, access.expiresInSeconds);

        TempData["Success"] = "Changes saved.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowProfileAsync(Guid userId, UpdateProfileRequestDto? form, CancellationToken ct)
    {
        var profile = await accounts.GetProfileAsync(userId, ct);
        if (profile is null)
            return SessionExpired();

        return View(nameof(Index), new ProfilePage(profile, form));
    }

    private IActionResult SessionExpired()
    {
        // После удаления аккаунта JWT может ещё действовать. Не возвращаем пользователя
        // в кабинет с теми же cookie при следующем открытии главной страницы.
        Response.DeleteAuthCookies();
        return Unauthorized();
    }
}
