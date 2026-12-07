using AMZN.Data.Entities;
using AMZN.Extensions;
using AMZN.Models.Dashboard;
using AMZN.Repositories.Admin;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AMZN.Controllers.Admin;

[Authorize]
[Route("Admin/Dashboard")]
public class AdminDashboardController : Controller
{
    private readonly AdminDashboardRepository _repository;

    public AdminDashboardController(AdminDashboardRepository repository)
    {
        _repository = repository;
    }

    [HttpGet("Summary")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        Guid? sellerId = User.GetUserIdOrNull();
        if (sellerId == null)
            return Forbid();

        bool isAdmin = User.IsInRole(nameof(UserRole.Admin));
        AdminDashboardSummary summary = await _repository.GetSummaryAsync(sellerId.Value, isAdmin, ct);
        return Json(summary);
    }
}
