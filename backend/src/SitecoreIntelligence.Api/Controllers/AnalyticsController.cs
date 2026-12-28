using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Services;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AnalyticsController : ControllerBase
{
    private readonly IAnalyticsToolExecutor _toolExecutor;

    public AnalyticsController(IAnalyticsToolExecutor toolExecutor)
    {
        _toolExecutor = toolExecutor;
    }

    [HttpGet("tools")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public IActionResult GetApprovedTools()
    {
        return Ok(_toolExecutor.ApprovedToolNames);
    }

    [HttpGet("tools/{toolName}")]
    [ProducesResponseType(typeof(AnalyticsToolEnvelope<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExecuteTool(
        string toolName,
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? comparePreset = null,
        [FromQuery] int top = 20,
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var result = await _toolExecutor.ExecuteToolAsync(toolName, preset, startDate, endDate, comparePreset, top, instanceId, ct);
        return Ok(result);
    }

    [HttpGet("pages")]
    public async Task<IActionResult> GetPages(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] int top = 20,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_page_performance", preset, startDate, endDate, null, top, null, ct));

    [HttpGet("campaigns")]
    public async Task<IActionResult> GetCampaigns(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_campaign_performance", preset, startDate, endDate, null, 20, null, ct));

    [HttpGet("goals")]
    public async Task<IActionResult> GetGoals(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_goal_conversions", preset, startDate, endDate, null, 20, null, ct));

    [HttpGet("sources")]
    public async Task<IActionResult> GetSources(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_traffic_sources", preset, startDate, endDate, null, 20, null, ct));

    [HttpGet("geography")]
    public async Task<IActionResult> GetGeography(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_geographic_distribution", preset, startDate, endDate, null, 20, null, ct));

    [HttpGet("devices")]
    public async Task<IActionResult> GetDevices(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("get_device_distribution", preset, startDate, endDate, null, 20, null, ct));

    [HttpGet("compare")]
    public async Task<IActionResult> ComparePeriods(
        [FromQuery] string? preset = "last_30_days",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? comparePreset = null,
        CancellationToken ct = default)
        => Ok(await _toolExecutor.ExecuteToolAsync("compare_reporting_periods", preset, startDate, endDate, comparePreset, 20, null, ct));
}
