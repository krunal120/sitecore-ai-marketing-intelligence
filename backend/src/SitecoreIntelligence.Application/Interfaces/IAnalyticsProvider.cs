using SitecoreIntelligence.Application.DTOs;

namespace SitecoreIntelligence.Application.Interfaces;

/// <summary>
/// Core analytics provider abstraction. Implemented by MockAnalyticsProvider (Development)
/// and SitecoreReportingProvider (Staging/Production).
/// </summary>
public interface IAnalyticsProvider
{
    string ProviderName { get; }
    bool IsMockData { get; }

    Task<KpiComparisonDto> GetTrafficSummaryAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<TrafficTrendPointDto>> GetEngagementTrendsAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<PagePerformanceDto>> GetPagePerformanceAsync(DateRangeQuery query, int top = 20, CancellationToken ct = default);
    Task<IReadOnlyList<CampaignPerformanceDto>> GetCampaignPerformanceAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<GoalConversionDto>> GetGoalConversionsAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<TrafficSourceDto>> GetTrafficSourcesAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceDistributionDto>> GetDeviceDistributionAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<GeographicDistributionDto>> GetGeographicDistributionAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<IReadOnlyList<AudienceSegmentSummaryDto>> GetAudienceSummaryAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<PeriodComparisonDto> CompareReportingPeriodsAsync(DateRangeQuery currentPeriod, DateRangeQuery previousPeriod, string currentLabel, string previousLabel, CancellationToken ct = default);
}
