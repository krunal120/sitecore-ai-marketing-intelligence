using System.ComponentModel.DataAnnotations;
using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Application.DTOs;

public record ForecastPointDto(
    string Date,
    long PredictedVisits,
    long PredictedConversions,
    long LowerBoundVisits,
    long UpperBoundVisits
);

public record ModelEvaluationDto(
    double? Mae,
    double? R2
);

public record PredictiveForecastDto(
    string ModelVersion,
    string TrainingPeriod,
    DateTime PredictionDateUtc,
    bool IsReliable,
    bool IsMockData,
    bool UsedPythonEngine,
    ModelEvaluationDto Evaluation,
    IReadOnlyList<ForecastPointDto> Forecast,
    IReadOnlyList<string> Limitations
);

public record GeneratedReportDto(
    string ReportType,
    string Title,
    string ReportingPeriod,
    bool IsMockData,
    DateTime GeneratedAtUtc,
    string ExecutiveSummary,
    KpiComparisonDto Kpis,
    IReadOnlyList<PagePerformanceDto> TopPages,
    IReadOnlyList<CampaignPerformanceDto> TopCampaigns,
    IReadOnlyList<MarketingInsightDto> Insights
);

public record CreateSitecoreInstanceRequest(
    [Required, MinLength(2), MaxLength(150)] string Name,
    [MaxLength(400)] string Description,
    SitecoreEnvironmentType Environment,
    AnalyticsProviderType ProviderType,
    [MaxLength(32)] string SitecoreVersion = "10.5"
);
