namespace SitecoreIntelligence.Application.Interfaces;

public record SitecoreConnectionSettings(
    string? MasterConnectionString,
    string? WebConnectionString,
    string? ReportingConnectionString,
    string? ReferenceDataConnectionString,
    string? XConnectUrl,
    string? XConnectCertThumbprint,
    string? XConnectCertBase64,
    string? XConnectCertPassword,
    string? ContentRootPath,
    string? ExcludedItemNames,
    string? ExcludedTemplatePatterns);

public interface ISitecoreConnectionResolver
{
    Task<SitecoreConnectionSettings> ResolveAsync(Guid? instanceId = null, CancellationToken ct = default);
}
