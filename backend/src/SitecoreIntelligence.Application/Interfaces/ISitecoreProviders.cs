using SitecoreIntelligence.Application.DTOs;

namespace SitecoreIntelligence.Application.Interfaces;

public interface ISitecoreContentProvider
{
    string ProviderName { get; }
    bool IsMockData { get; }
    Task<IReadOnlyList<ContentItemSummaryDto>> GetContentSummaryAsync(Guid? instanceId = null, CancellationToken ct = default);
}

public interface ISitecoreXConnectProvider
{
    string ProviderName { get; }
    bool IsMockData { get; }
    Task<IReadOnlyList<VisitorJourneySummaryDto>> GetVisitorJourneysAsync(DateRangeQuery query, CancellationToken ct = default);
    Task<long?> GetUniqueVisitorsCountAsync(DateRangeQuery query, CancellationToken ct = default);
}

public interface ISitecoreReferenceDataProvider
{
    string ProviderName { get; }
    bool IsMockData { get; }
    Task<IReadOnlyList<MarketingDefinitionDto>> GetCampaignDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default);
    Task<IReadOnlyList<MarketingDefinitionDto>> GetGoalDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default);
}

public interface IAnalyticsDataSourceHealth
{
    Task<DiagnosticsOverviewDto> CheckAllSourcesAsync(CancellationToken ct = default);
}

public record ContentItemSummaryDto(
    string ItemId,
    string Name,
    string Path,
    string TemplateName,
    bool IsPublishedToWeb,
    bool HasUnpublishedChanges,
    bool HasSeoMetadata
);

public record VisitorJourneySummaryDto(
    string JourneyId,
    string EntryPage,
    string ExitPage,
    IReadOnlyList<string> PageSequence,
    long VisitorCount,
    double CompletionRatePercent
);

public record MarketingDefinitionDto(
    string Id,
    string Name,
    string Category,
    bool IsActive
);
