using AMZN.Extensions;
using AMZN.Models.User;
using AMZN.Services.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Admin;

[Authorize(Roles = "Admin")]
[Route("Admin/Users")]
[AutoValidateAntiforgeryToken]
public class AdminUsersController : Controller
{
    private readonly AdminUserService _adminUserService;

    public AdminUsersController(AdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    [HttpGet("Create")]
    public IActionResult Create()
    {
        return View(new UserSignUpViewModel
        {
            Form = new UserSignUpFormModel { Role = "User" }
        });
    }

    [HttpPost("Create")]
    [EnableRateLimiting(RateLimitingExtensions.RegistrationPolicy)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] UserSignUpFormModel form)
    {
        if (!ModelState.IsValid)
            return View(new UserSignUpViewModel { Form = form });

        var errors = await _adminUserService.RegisterUser(form);
        foreach (var error in errors)
            ModelState.AddModelError($"Form.{error.Key}", error.Value);

        if (!ModelState.IsValid)
            return View(new UserSignUpViewModel { Form = form });

        TempData["Success"] = "User added successfully!";
        return RedirectToAction(nameof(Create));
    }
}
