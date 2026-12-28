using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class IntelligenceController : ControllerBase
{
    private readonly IMarketingIntelligenceService _intelligenceService;
    private readonly IAnalyticsToolExecutor _toolExecutor;

    public IntelligenceController(
        IMarketingIntelligenceService intelligenceService,
        IAnalyticsToolExecutor toolExecutor)
    {
        _intelligenceService = intelligenceService;
        _toolExecutor = toolExecutor;
    }

    [HttpGet("insights")]
    [ProducesResponseType(typeof(IReadOnlyList<MarketingInsightDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInsights(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _intelligenceService.GenerateInsightsAsync(preset, instanceId, ct));

    [HttpGet("opportunities")]
    [ProducesResponseType(typeof(IReadOnlyList<MarketingOpportunityDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOpportunities(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _intelligenceService.GetOrGenerateOpportunitiesAsync(preset, instanceId, ct));

    [HttpPost("opportunities/refresh")]
    [ProducesResponseType(typeof(IReadOnlyList<MarketingOpportunityDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> RefreshOpportunities(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _intelligenceService.RefreshOpportunitiesAsync(preset, instanceId, ct));

    [HttpPatch("opportunities/{id:guid}/status")]
    [ProducesResponseType(typeof(MarketingOpportunityDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateOpportunityStatus(
        Guid id,
        [FromBody] UpdateOpportunityStatusRequest request,
        CancellationToken ct = default)
    {
        var updated = await _intelligenceService.UpdateOpportunityStatusAsync(id, request.Status, ct);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpGet("content")]
    [ProducesResponseType(typeof(ContentIntelligenceDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetContent(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _intelligenceService.GetContentIntelligenceAsync(preset, instanceId, ct));

    [HttpGet("journeys")]
    public async Task<IActionResult> GetJourneys(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_journey_analysis", preset, null, null, null, 20, instanceId, ct));

    [HttpGet("segments")]
    public async Task<IActionResult> GetSegments(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_audience_summary", preset, null, null, null, 20, instanceId, ct));
}
