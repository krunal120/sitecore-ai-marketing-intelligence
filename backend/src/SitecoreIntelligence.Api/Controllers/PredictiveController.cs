using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PredictiveController : ControllerBase
{
    private readonly IPredictiveAnalyticsService _predictiveService;

    public PredictiveController(IPredictiveAnalyticsService predictiveService)
    {
        _predictiveService = predictiveService;
    }

    [HttpGet("forecast")]
    [ProducesResponseType(typeof(PredictiveForecastDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetForecast(
        [FromQuery] int horizonDays = 14,
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
    {
        return Ok(await _predictiveService.ForecastTrafficAsync(horizonDays, instanceId, ct));
    }
}
