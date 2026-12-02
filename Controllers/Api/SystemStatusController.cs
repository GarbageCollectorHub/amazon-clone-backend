using System.Globalization;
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
        var status = await _databaseReadiness.CheckAsync(ct);
        if (status.IsReady)
            return NoContent();

        Response.Headers.RetryAfter = status.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
        return StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
}
