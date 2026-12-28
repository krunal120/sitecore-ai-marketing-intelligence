using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Application.DTOs;

public record DataSourceStatusDto(
    string Name,
    DataSourceType Type,
    ConnectionHealthStatus Status,
    bool IsReadOnly,
    string Message,
    long LatencyMs,
    DateTime CheckedAtUtc
);

public record SitecoreInstanceSummaryDto(
    Guid Id,
    string Name,
    string Description,
    SitecoreEnvironmentType Environment,
    AnalyticsProviderType ProviderType,
    string SitecoreVersion,
    bool IsActive,
    bool IsDefault,
    DateTime? LastSyncAtUtc,
    IReadOnlyList<DataSourceStatusDto> DataSources
);

public record DiagnosticsOverviewDto(
    string ActiveProvider,
    bool IsMockMode,
    string EnvironmentName,
    DateTime CheckedAtUtc,
    IReadOnlyList<DataSourceStatusDto> Sources
);
