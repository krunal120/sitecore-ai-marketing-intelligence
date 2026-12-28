namespace SitecoreIntelligence.Application.DTOs;

public record AnalyticsToolEnvelope<T>(
    string ToolName,
    string ProviderName,
    bool IsMockData,
    string ReportingPeriod,
    DateTime StartDateUtc,
    DateTime EndDateUtc,
    T Data,
    IReadOnlyList<string> DataSources,
    IReadOnlyList<string> Limitations
);

public record PeriodComparisonItemDto(
    string MetricName,
    double? CurrentValue,
    double? PreviousValue,
    double? AbsoluteChange,
    double? PercentChange,
    bool IsAvailable
);

public record PeriodComparisonDto(
    string CurrentPeriodLabel,
    string PreviousPeriodLabel,
    IReadOnlyList<PeriodComparisonItemDto> Metrics
);

public record AudienceSegmentSummaryDto(
    string SegmentId,
    string SegmentName,
    string Criteria,
    bool IsSitecoreNativeSegment,
    long VisitorCount,
    double SharePercent,
    double AvgEngagementScore,
    double ConversionRatePercent
);
