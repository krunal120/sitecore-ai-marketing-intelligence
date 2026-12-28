using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Services;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly AnalyticsService _analyticsService;

    public DashboardController(AnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(DashboardOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var overview = await _analyticsService.GetDashboardOverviewAsync(preset, startDate, endDate, instanceId, ct);
        return Ok(overview);
    }
}
