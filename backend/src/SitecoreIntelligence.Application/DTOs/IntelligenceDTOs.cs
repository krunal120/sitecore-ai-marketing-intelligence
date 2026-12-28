using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Application.DTOs;

public record MarketingInsightDto(
    Guid Id,
    string Title,
    string Description,
    string SupportingAnalytics,
    string ReportingPeriod,
    string ComparisonPeriod,
    string BusinessImpact,
    string RecommendedAction,
    InsightPriority Priority,
    double Confidence,
    bool IsMockData,
    DateTime GeneratedAtUtc
);

public record MarketingOpportunityDto(
    Guid Id,
    string ProblemIdentified,
    string SupportingAnalytics,
    string PotentialBusinessImpact,
    string RecommendedAction,
    InsightPriority Priority,
    double Confidence,
    OpportunityStatus Status,
    bool IsMockData,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc
);

public record UpdateOpportunityStatusRequest(
    OpportunityStatus Status
);

public record ContentIntelligenceDto(
    bool IsMockData,
    IReadOnlyList<PagePerformanceDto> Pages,
    IReadOnlyList<Interfaces.ContentItemSummaryDto> ContentItems
);
