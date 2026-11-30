using AMZN.Extensions;
using AMZN.Services.Home;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AMZN.Controllers.Api;

[ApiController]
[ApiExplorerSettings(IgnoreApi = true)]
[Route("api/status")]
public sealed class SystemStatusController : ControllerBase
{
    private readonly DatabaseReadinessService _databaseReadiness;

    public SystemStatusController(DatabaseReadinessService databaseReadiness)
    {
        _databaseReadiness = databaseReadiness;
    }

    [HttpGet("database", Name = "DatabaseStatus")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingExtensions.DatabaseStatusPolicy)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Database(CancellationToken ct)
    {
        if (await _databaseReadiness.CheckAsync(ct))
            return NoContent();

        return StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}
