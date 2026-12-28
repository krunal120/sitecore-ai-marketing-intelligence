namespace SitecoreIntelligence.Application.DTOs;

public record DateRangeQuery(
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    string Preset = "last_30_days",
    Guid? SitecoreInstanceId = null
);

public record MetricValue<T>(
    T? Value,
    bool IsAvailable,
    string? UnavailableReason = null
) where T : struct;

public record KpiComparisonDto(
    MetricValue<long> TotalVisits,
    double? VisitsChangePercent,
    MetricValue<long> UniqueVisitors,
    double? UniqueVisitorsChangePercent,
    MetricValue<long> PageViews,
    double? PageViewsChangePercent,
    MetricValue<double> AvgEngagementScore,
    double? AvgEngagementChangePercent,
    MetricValue<double> BounceRatePercent,
    double? BounceRateChangePercent,
    MetricValue<long> GoalConversions,
    double? GoalConversionsChangePercent,
    MetricValue<double> ConversionRatePercent,
    double? ConversionRateChangePercent
);

public record TrafficTrendPointDto(
    string Date,
    long Visits,
    long PageViews,
    long GoalConversions,
    double AvgEngagement
);

public record PagePerformanceDto(
    string PageId,
    string PageName,
    string Url,
    long Visits,
    long PageViews,
    double AvgTimeOnPageSeconds,
    double BounceRatePercent,
    double EngagementScore,
    long GoalConversions,
    double ExitRatePercent
);

public record CampaignPerformanceDto(
    string CampaignId,
    string CampaignName,
    string Channel,
    long Visits,
    double EngagementScore,
    long GoalConversions,
    double ConversionRatePercent
);

public record TrafficSourceDto(
    string Source,
    string Medium,
    long Visits,
    double SharePercent,
    long GoalConversions,
    double ConversionRatePercent
);

public record DeviceDistributionDto(
    string DeviceType,
    long Visits,
    double SharePercent
);

public record GeographicDistributionDto(
    string Country,
    string CountryCode,
    long Visits,
    double SharePercent,
    long GoalConversions
);

public record GoalConversionDto(
    string GoalId,
    string GoalName,
    long Conversions,
    double ConversionRatePercent,
    double EngagementValue
);

public record DashboardOverviewDto(
    string ProviderName,
    bool IsMockData,
    string ReportingPeriodLabel,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    KpiComparisonDto Kpis,
    IReadOnlyList<TrafficTrendPointDto> TrafficTrends,
    IReadOnlyList<PagePerformanceDto> TopPages,
    IReadOnlyList<PagePerformanceDto> UnderperformingPages,
    IReadOnlyList<CampaignPerformanceDto> TopCampaigns,
    IReadOnlyList<TrafficSourceDto> TrafficSources,
    IReadOnlyList<DeviceDistributionDto> DeviceDistribution,
    IReadOnlyList<GeographicDistributionDto> GeographicDistribution,
    IReadOnlyList<GoalConversionDto> GoalConversions,
    IReadOnlyList<string> DataSourcesUsed,
    IReadOnlyList<string> Limitations
);
