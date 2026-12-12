using AMZN.DTOs.Auth;
using AMZN.Extensions;
using AMZN.Models.Promotions;
using AMZN.Models.User;
using AMZN.Services.Admin;
using AMZN.Services.Auth;
using AMZN.Security.Tokens;
using AMZN.ErrorHandling;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[AutoValidateAntiforgeryToken]
public class AdminController : Controller
{
    private readonly IAuthService _authService;
    private readonly ILogger<AdminController> _logger;
    private readonly AdminUserService _adminUserService;
    private readonly AdminPromotionService _adminPromotionService;

    public AdminController(
        IAuthService authService,
        ILogger<AdminController> logger,
        AdminUserService adminUserService,
        AdminPromotionService adminPromotionService)
    {
        _authService = authService;
        _logger = logger;
        _adminUserService = adminUserService;
        _adminPromotionService = adminPromotionService;
    }

    public IActionResult SignUp()
    {
        return View(new UserSignUpViewModel());
    }

    [HttpPost]
    [EnableRateLimiting(RateLimitingExtensions.RegistrationPolicy)]
    public async Task<IActionResult> Register([Bind(Prefix = "Form")] UserSignUpFormModel form)
    {
        if (ModelState.IsValid)
        {
            AddFormErrors(await _adminUserService.RegisterUser(form));
            if (ModelState.IsValid)
            {
                TempData["Success"] = "Account created successfully!";
                return RedirectToAction(nameof(SignUp));
            }
        }

        return View("SignUp", new UserSignUpViewModel { Form = form });
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.LoginPolicy)]
    public async Task<IActionResult> Login([FromForm] LoginRequestDto? request)
    {
        if (request == null || !ModelState.IsValid)
        {
            return BadRequest(new { message = "Email and password are required" });
        }


        try
        {
            AuthResponseDto response = await _authService.LoginAsync(request);
            SetAuthCookies(response);

            TempData["Success"] = "Signed in successfully!";
            return Ok();
        }
        catch (ApiException exception)
        {
            return StatusCode(exception.StatusCode, new { code = exception.Code, message = exception.Message });
        }
    }

    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.LoginPolicy)]
    public async Task<IActionResult> DemoLogin([FromServices] IConfiguration configuration)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "AdminProducts");

        string? email = configuration["DemoAccount:Email"];
        string? password = configuration["DemoAccount:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            TempData["DemoLoginError"] = "The demo account is currently unavailable.";
            return RedirectToAction("Index", "Home");
        }

        try
        {
            AuthResponseDto response = await _authService.LoginAsync(new LoginRequestDto { Email = email, Password = password });
            SetAuthCookies(response);
            return RedirectToAction("Index", "AdminProducts");
        }
        catch (ApiException exception) when (exception.Code is ErrorCodes.AuthInvalidCredentials or ErrorCodes.DatabaseUnavailable)
        {
            TempData["DemoLoginError"] = exception.Code == ErrorCodes.DatabaseUnavailable
                ? "The database may still be starting up. Wait a little, then try the demo again."
                : "The demo account is currently unavailable.";
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Logout()
    {
        string? refreshToken = Request.Cookies[JwtConfiguration.RefreshTokenCookieName];
        try
        {
            await _authService.RevokeRefreshTokenAsync(refreshToken);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to revoke refresh token during MVC logout");
        }

        DeleteAuthCookies();
        TempData["Success"] = "Signed out successfully!";
        return RedirectToAction("Index", "Home");
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Promotions()
    {
        PromotionViewModel viewModel = new();
        return View(viewModel);
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [EnableRateLimiting(RateLimitingExtensions.CatalogWritesPolicy)]
    public async Task<IActionResult> AddPromotion([Bind(Prefix = "Form")] PromotionFormModel form)
    {
        if (ModelState.IsValid)
        {
            AddFormErrors(await _adminPromotionService.AddPromotionAsync(form));
            if (ModelState.IsValid)
            {
                TempData["Success"] = "Promotion added successfully!";
                return RedirectToAction(nameof(Promotions));
            }
        }

        return View("Promotions", new PromotionViewModel { Form = form });
    }

    private void AddFormErrors(Dictionary<string, string> errors)
    {
        foreach (var error in errors)
            ModelState.AddModelError($"Form.{error.Key}", error.Value);
    }

    private void SetAuthCookies(AuthResponseDto response)
    {
        Response.Cookies.Append(
            JwtConfiguration.AccessTokenCookieName,
            response.AccessToken,
            CreateCookieOptions(TimeSpan.FromSeconds(response.ExpiresInSeconds)));

        Response.Cookies.Append(
            JwtConfiguration.RefreshTokenCookieName,
            response.RefreshToken,
            CreateCookieOptions(TimeSpan.FromSeconds(response.RefreshExpiresInSeconds)));
    }

    private CookieOptions CreateCookieOptions(TimeSpan maxAge)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            IsEssential = true,
            Path = "/",
            MaxAge = maxAge
        };
    }

    private void DeleteAuthCookies()
    {
        var options = new CookieOptions
        {
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        };

        Response.Cookies.Delete(JwtConfiguration.AccessTokenCookieName, options);
        Response.Cookies.Delete(JwtConfiguration.RefreshTokenCookieName, options);
    }
}
