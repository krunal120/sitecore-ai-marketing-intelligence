using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Application.Services;

public interface IAnalyticsToolExecutor
{
    IReadOnlyList<string> ApprovedToolNames { get; }
    Task<AnalyticsToolEnvelope<object>> ExecuteToolAsync(
        string toolName,
        string? preset = "last_30_days",
        DateTime? startDate = null,
        DateTime? endDate = null,
        string? comparePreset = null,
        int top = 20,
        Guid? instanceId = null,
        CancellationToken ct = default);
}

public class AnalyticsToolRegistry : IAnalyticsToolExecutor
{
    private readonly IAnalyticsProvider _analyticsProvider;
    private readonly ISitecoreContentProvider _contentProvider;
    private readonly ISitecoreXConnectProvider _xConnectProvider;

    public static readonly IReadOnlyList<string> AllApprovedTools =
    [
        "get_traffic_summary",
        "get_page_performance",
        "get_campaign_performance",
        "get_goal_conversions",
        "get_traffic_sources",
        "get_engagement_trends",
        "get_journey_analysis",
        "get_audience_summary",
        "get_content_performance",
        "get_device_distribution",
        "get_geographic_distribution",
        "compare_reporting_periods"
    ];

    public IReadOnlyList<string> ApprovedToolNames => AllApprovedTools;

    public AnalyticsToolRegistry(
        IAnalyticsProvider analyticsProvider,
        ISitecoreContentProvider contentProvider,
        ISitecoreXConnectProvider xConnectProvider)
    {
        _analyticsProvider = analyticsProvider;
        _contentProvider = contentProvider;
        _xConnectProvider = xConnectProvider;
    }

    public async Task<AnalyticsToolEnvelope<object>> ExecuteToolAsync(
        string toolName,
        string? preset = "last_30_days",
        DateTime? startDate = null,
        DateTime? endDate = null,
        string? comparePreset = null,
        int top = 20,
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(toolName) || !AllApprovedTools.Contains(toolName))
        {
            throw new ArgumentException($"Tool '{toolName}' is not an approved analytics function.");
        }

        top = Math.Clamp(top, 1, 100);
        var (query, label) = DateRangeResolver.Resolve(preset, startDate, endDate, instanceId);
        if (query.StartDateUtc > query.EndDateUtc)
        {
            throw new ArgumentException("StartDateUtc cannot be later than EndDateUtc.");
        }

        object data = toolName switch
        {
            "get_traffic_summary" => await _analyticsProvider.GetTrafficSummaryAsync(query, ct),
            "get_page_performance" => await _analyticsProvider.GetPagePerformanceAsync(query, top, ct),
            "get_campaign_performance" => await _analyticsProvider.GetCampaignPerformanceAsync(query, ct),
            "get_goal_conversions" => await _analyticsProvider.GetGoalConversionsAsync(query, ct),
            "get_traffic_sources" => await _analyticsProvider.GetTrafficSourcesAsync(query, ct),
            "get_engagement_trends" => await _analyticsProvider.GetEngagementTrendsAsync(query, ct),
            "get_journey_analysis" => await _xConnectProvider.GetVisitorJourneysAsync(query, ct),
            "get_audience_summary" => await _analyticsProvider.GetAudienceSummaryAsync(query, ct),
            "get_content_performance" => await _contentProvider.GetContentSummaryAsync(instanceId, ct),
            "get_device_distribution" => await _analyticsProvider.GetDeviceDistributionAsync(query, ct),
            "get_geographic_distribution" => await _analyticsProvider.GetGeographicDistributionAsync(query, ct),
            "compare_reporting_periods" => await ExecuteCompareAsync(query, label, comparePreset, instanceId, ct),
            _ => throw new ArgumentException($"Unsupported tool '{toolName}'.")
        };

        var limitations = _analyticsProvider.IsMockData
            ? new[] { "Simulated mock analytics data in Development mode." }
            : Array.Empty<string>();

        return new AnalyticsToolEnvelope<object>(
            ToolName: toolName,
            ProviderName: _analyticsProvider.ProviderName,
            IsMockData: _analyticsProvider.IsMockData,
            ReportingPeriod: label,
            StartDateUtc: query.StartDateUtc,
            EndDateUtc: query.EndDateUtc,
            Data: data,
            DataSources: new[] { _analyticsProvider.ProviderName },
            Limitations: limitations
        );
    }

    private async Task<PeriodComparisonDto> ExecuteCompareAsync(
        DateRangeQuery currentQuery,
        string currentLabel,
        string? comparePreset,
        Guid? instanceId,
        CancellationToken ct)
    {
        DateRangeQuery previousQuery;
        string previousLabel;

        if (!string.IsNullOrWhiteSpace(comparePreset))
        {
            (previousQuery, previousLabel) = DateRangeResolver.Resolve(comparePreset, null, null, instanceId);
        }
        else
        {
            var span = currentQuery.EndDateUtc - currentQuery.StartDateUtc;
            var prevEnd = currentQuery.StartDateUtc.AddTicks(-1);
            var prevStart = prevEnd - span;
            previousQuery = new DateRangeQuery(prevStart, prevEnd, "previous_period", instanceId);
            previousLabel = $"Previous period ({prevStart:MMM d} - {prevEnd:MMM d})";
        }

        return await _analyticsProvider.CompareReportingPeriodsAsync(currentQuery, previousQuery, currentLabel, previousLabel, ct);
    }
}
