using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Persistence;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

public class SitecoreConnectionResolver : ISitecoreConnectionResolver
{
    private const string ProtectorPurpose = "SitecoreIntelligence.DataSources.v1";

    private readonly AppDbContext _dbContext;
    private readonly IConfiguration _configuration;
    private readonly IDataProtector _protector;
    private readonly ILogger<SitecoreConnectionResolver> _logger;

    public SitecoreConnectionResolver(
        AppDbContext dbContext,
        IConfiguration configuration,
        IDataProtectionProvider dataProtectionProvider,
        ILogger<SitecoreConnectionResolver> logger)
    {
        _dbContext = dbContext;
        _configuration = configuration;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
        _logger = logger;
    }

    public async Task<SitecoreConnectionSettings> ResolveAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        var fallback = FromConfiguration(_configuration);

        try
        {
            var query = _dbContext.SitecoreInstances
                .AsNoTracking()
                .Include(i => i.DataSources)
                .Where(i => i.IsActive);

            var instance = instanceId.HasValue
                ? await query.FirstOrDefaultAsync(i => i.Id == instanceId.Value, ct)
                : await query.OrderByDescending(i => i.IsDefault).FirstOrDefaultAsync(ct);

            if (instance is null || instance.DataSources.Count == 0)
            {
                return fallback;
            }

            string? master = null, web = null, reporting = null, refData = null;
            string? xConnectUrl = null, xConnectThumb = null, xConnectBase64 = null, xConnectPass = null;
            string? contentRoot = null, excludedNames = null, excludedTemplates = null;

            foreach (var ds in instance.DataSources.Where(d => d.IsEnabled && !string.IsNullOrWhiteSpace(d.EncryptedConnectionConfig)))
            {
                try
                {
                    var json = _protector.Unprotect(ds.EncryptedConnectionConfig!);
                    var cfg = JsonSerializer.Deserialize<StoredDataSourceConfig>(json);
                    if (cfg is null) continue;

                    switch (ds.Type)
                    {
                        case DataSourceType.MasterDb:
                            master = NullIfEmpty(cfg.ConnectionString) ?? master;
                            contentRoot = NullIfEmpty(cfg.ContentRootPath) ?? contentRoot;
                            excludedNames = NullIfEmpty(cfg.ExcludedItemNames) ?? excludedNames;
                            excludedTemplates = NullIfEmpty(cfg.ExcludedTemplatePatterns) ?? excludedTemplates;
                            break;
                        case DataSourceType.WebDb:
                            web = NullIfEmpty(cfg.ConnectionString) ?? web;
                            break;
                        case DataSourceType.ReportingDb:
                            reporting = NullIfEmpty(cfg.ConnectionString) ?? reporting;
                            refData = NullIfEmpty(cfg.ReferenceDataConnectionString) ?? refData;
                            break;
                        case DataSourceType.XConnect:
                            xConnectUrl = NullIfEmpty(cfg.EndpointUrl) ?? xConnectUrl;
                            xConnectThumb = NullIfEmpty(cfg.CertificateThumbprint) ?? xConnectThumb;
                            xConnectBase64 = NullIfEmpty(cfg.CertificateBase64) ?? xConnectBase64;
                            xConnectPass = NullIfEmpty(cfg.CertificatePassword) ?? xConnectPass;
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to decrypt connection config for DataSource {DataSourceId}.", ds.Id);
                }
            }

            return new SitecoreConnectionSettings(
                MasterConnectionString: master ?? fallback.MasterConnectionString,
                WebConnectionString: web ?? fallback.WebConnectionString,
                ReportingConnectionString: reporting ?? fallback.ReportingConnectionString,
                ReferenceDataConnectionString: refData ?? fallback.ReferenceDataConnectionString,
                XConnectUrl: xConnectUrl ?? fallback.XConnectUrl,
                XConnectCertThumbprint: xConnectThumb ?? fallback.XConnectCertThumbprint,
                XConnectCertBase64: xConnectBase64 ?? fallback.XConnectCertBase64,
                XConnectCertPassword: xConnectPass ?? fallback.XConnectCertPassword,
                ContentRootPath: contentRoot ?? fallback.ContentRootPath,
                ExcludedItemNames: excludedNames ?? fallback.ExcludedItemNames,
                ExcludedTemplatePatterns: excludedTemplates ?? fallback.ExcludedTemplatePatterns
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Falling back to IConfiguration Sitecore settings.");
            return fallback;
        }
    }

    public string ProtectConfig(StoredDataSourceConfig config)
    {
        var json = JsonSerializer.Serialize(config);
        return _protector.Protect(json);
    }

    public StoredDataSourceConfig? UnprotectConfig(string? encrypted)
    {
        if (string.IsNullOrWhiteSpace(encrypted)) return null;
        try
        {
            return JsonSerializer.Deserialize<StoredDataSourceConfig>(_protector.Unprotect(encrypted));
        }
        catch
        {
            return null;
        }
    }

    public static SitecoreConnectionSettings FromConfiguration(IConfiguration configuration) => new(
        MasterConnectionString: configuration["Sitecore:MasterConnectionString"],
        WebConnectionString: configuration["Sitecore:WebConnectionString"],
        ReportingConnectionString: configuration["Sitecore:ReportingConnectionString"],
        ReferenceDataConnectionString: configuration["Sitecore:ReferenceDataConnectionString"],
        XConnectUrl: configuration["Sitecore:XConnectUrl"],
        XConnectCertThumbprint: configuration["Sitecore:XConnectCertificateThumbprint"] ?? configuration["Sitecore:XConnectCertThumbprint"],
        XConnectCertBase64: configuration["Sitecore:XConnectCertBase64"],
        XConnectCertPassword: configuration["Sitecore:XConnectCertPassword"],
        ContentRootPath: configuration["Sitecore:ContentRootPath"],
        ExcludedItemNames: configuration["Sitecore:ExcludedItemNames"],
        ExcludedTemplatePatterns: configuration["Sitecore:ExcludedTemplatePatterns"]
    );

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public record StoredDataSourceConfig(
        string? ConnectionString = null,
        string? ReferenceDataConnectionString = null,
        string? EndpointUrl = null,
        string? CertificateThumbprint = null,
        string? CertificateBase64 = null,
        string? CertificatePassword = null,
        string? ContentRootPath = null,
        string? ExcludedItemNames = null,
        string? ExcludedTemplatePatterns = null);
}
