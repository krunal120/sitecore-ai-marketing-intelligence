namespace SitecoreIntelligence.Domain.Enums;

public enum AnalyticsProviderType
{
    Mock = 0,
    Sitecore = 1
}

public enum SitecoreEnvironmentType
{
    Development = 0,
    Staging = 1,
    Production = 2
}

public enum DataSourceType
{
    AppDatabase = 0,
    ReportingDb = 1,
    MasterDb = 2,
    WebDb = 3,
    XConnect = 4,
    ReferenceData = 5,
    SitecoreApi = 6,
    OpenAI = 7
}

public enum ConnectionHealthStatus
{
    Healthy = 0,
    Degraded = 1,
    Unavailable = 2,
    NotConfigured = 3
}

public enum OpportunityStatus
{
    New = 0,
    Reviewed = 1,
    InProgress = 2,
    Completed = 3,
    Dismissed = 4
}

public enum InsightPriority
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}
