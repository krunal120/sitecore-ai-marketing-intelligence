using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Domain.Entities;

public class SitecoreInstance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SitecoreEnvironmentType Environment { get; set; } = SitecoreEnvironmentType.Development;
    public AnalyticsProviderType ProviderType { get; set; } = AnalyticsProviderType.Mock;
    public string SitecoreVersion { get; set; } = "10.5";
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastSyncAtUtc { get; set; }

    public ICollection<DataSource> DataSources { get; set; } = new List<DataSource>();
    public ICollection<AnalyticsSyncHistory> SyncHistory { get; set; } = new List<AnalyticsSyncHistory>();
}

public class DataSource
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SitecoreInstanceId { get; set; }
    public SitecoreInstance SitecoreInstance { get; set; } = null!;

    public DataSourceType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public bool IsReadOnly { get; set; } = true;
    public string? EncryptedConnectionConfig { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<DataSourceHealth> HealthChecks { get; set; } = new List<DataSourceHealth>();
}

public class DataSourceHealth
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DataSourceId { get; set; }
    public DataSource DataSource { get; set; } = null!;

    public ConnectionHealthStatus Status { get; set; }
    public string Message { get; set; } = string.Empty;
    public long LatencyMs { get; set; }
    public DateTime CheckedAtUtc { get; set; } = DateTime.UtcNow;
}

public class AnalyticsSyncHistory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SitecoreInstanceId { get; set; }
    public SitecoreInstance SitecoreInstance { get; set; } = null!;

    public DataSourceType SourceType { get; set; }
    public string Status { get; set; } = "Pending";
    public int RecordsProcessed { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
}
