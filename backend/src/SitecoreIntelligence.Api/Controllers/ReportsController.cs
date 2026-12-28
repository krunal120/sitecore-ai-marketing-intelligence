using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ReportsController : ControllerBase
{
    private readonly AnalyticsService _analyticsService;
    private readonly IMarketingIntelligenceService _intelligenceService;
    private readonly IAICompletionService? _aiCompletion;

    public ReportsController(
        AnalyticsService analyticsService,
        IMarketingIntelligenceService intelligenceService,
        IAICompletionService? aiCompletion = null)
    {
        _analyticsService = analyticsService;
        _intelligenceService = intelligenceService;
        _aiCompletion = aiCompletion;
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(GeneratedReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetReportSummary(
        [FromQuery] string reportType = "monthly",
        [FromQuery] string preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var overview = await _analyticsService.GetDashboardOverviewAsync(preset, null, null, instanceId, ct);
        var insights = await _intelligenceService.GenerateInsightsAsync(preset, instanceId, ct);

        var summary = $"Executive Summary ({overview.ReportingPeriodLabel}): " +
            $"{overview.Kpis.TotalVisits.Value:N0} visits, {overview.Kpis.GoalConversions.Value:N0} goal conversions " +
            $"({overview.Kpis.ConversionRatePercent.Value:F2}% conversion rate), and {insights.Count} automated insights identified.";

        if (_aiCompletion is { IsConfigured: true })
        {
            var aiPayload = JsonSerializer.Serialize(new
            {
                period = overview.ReportingPeriodLabel,
                reportType,
                kpis = new
                {
                    visits = overview.Kpis.TotalVisits.Value,
                    uniqueVisitors = overview.Kpis.UniqueVisitors.Value,
                    pageViews = overview.Kpis.PageViews.Value,
                    bounceRatePct = overview.Kpis.BounceRatePercent.Value,
                    goalConversions = overview.Kpis.GoalConversions.Value,
                    conversionRatePct = overview.Kpis.ConversionRatePercent.Value
                },
                topPages = overview.TopPages.Take(5).Select(p => new { p.PageName, p.Visits, p.GoalConversions }),
                topCampaigns = overview.TopCampaigns.Take(5).Select(c => new { c.CampaignName, c.Visits, c.GoalConversions }),
                keyInsights = insights.Take(4).Select(i => new { i.Title, i.RecommendedAction })
            });

            var aiSummary = await _aiCompletion.CompleteAsync(
                "You are a marketing analytics director. Write a concise 3-4 sentence executive summary for leadership based ONLY on the provided JSON metrics. Highlight performance, top drivers, and the #1 recommended improvement.",
                aiPayload,
                expectJson: false,
                ct);

            if (!string.IsNullOrWhiteSpace(aiSummary))
            {
                summary = aiSummary.Trim();
            }
        }

        var report = new GeneratedReportDto(
            ReportType: reportType,
            Title: $"{char.ToUpper(reportType[0])}{reportType[1..]} Marketing Intelligence Report",
            ReportingPeriod: overview.ReportingPeriodLabel,
            IsMockData: overview.IsMockData,
            GeneratedAtUtc: DateTime.UtcNow,
            ExecutiveSummary: summary,
            Kpis: overview.Kpis,
            TopPages: overview.TopPages,
            TopCampaigns: overview.TopCampaigns,
            Insights: insights
        );

        return Ok(report);
    }

    [HttpGet("export/csv")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] string preset = "last_30_days",
        [FromQuery] Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var overview = await _analyticsService.GetDashboardOverviewAsync(preset, null, null, instanceId, ct);
        var sb = new StringBuilder();
        sb.AppendLine("Category,Name,Metric,Value");
        sb.AppendLine($"KPI,Total Visits,Count,{overview.Kpis.TotalVisits.Value}");
        sb.AppendLine($"KPI,Unique Visitors,Count,{overview.Kpis.UniqueVisitors.Value}");
        sb.AppendLine($"KPI,Page Views,Count,{overview.Kpis.PageViews.Value}");
        sb.AppendLine($"KPI,Goal Conversions,Count,{overview.Kpis.GoalConversions.Value}");
        foreach (var p in overview.TopPages)
        {
            sb.AppendLine($"TopPage,\"{p.PageName.Replace("\"", "\"\"")}\",Visits,{p.Visits}");
        }
        foreach (var c in overview.TopCampaigns)
        {
            sb.AppendLine($"Campaign,\"{c.CampaignName.Replace("\"", "\"\"")}\",Conversions,{c.GoalConversions}");
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"sitecore-report-{preset}.csv");
    }
}
