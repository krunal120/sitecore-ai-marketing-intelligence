using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Providers.Sitecore;

namespace SitecoreIntelligence.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DataSourcesController : ControllerBase
{
    private readonly IAnalyticsDataSourceHealth _healthService;
    private readonly ISitecoreSyncService _syncService;
    private readonly AppDbContext _dbContext;
    private readonly SitecoreConnectionResolver _connectionResolver;
    private readonly IConfiguration _configuration;

    public DataSourcesController(
        IAnalyticsDataSourceHealth healthService,
        ISitecoreSyncService syncService,
        AppDbContext dbContext,
        SitecoreConnectionResolver connectionResolver,
        IConfiguration configuration)
    {
        _healthService = healthService;
        _syncService = syncService;
        _dbContext = dbContext;
        _connectionResolver = connectionResolver;
        _configuration = configuration;
    }

    [HttpGet("diagnostics")]
    [ProducesResponseType(typeof(DiagnosticsOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDiagnostics(CancellationToken ct)
    {
        var diagnostics = await _healthService.CheckAllSourcesAsync(ct);
        return Ok(diagnostics);
    }

    [HttpGet("instances")]
    [ProducesResponseType(typeof(IReadOnlyList<SitecoreInstanceSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetInstances(CancellationToken ct)
    {
        var instances = await _dbContext.SitecoreInstances
            .AsNoTracking()
            .Include(i => i.DataSources)
            .OrderByDescending(i => i.IsDefault)
            .ThenBy(i => i.Name)
            .ToListAsync(ct);

        var dtos = instances.Select(i => new SitecoreInstanceSummaryDto(
            i.Id,
            i.Name,
            i.Description,
            i.Environment,
            i.ProviderType,
            i.SitecoreVersion,
            i.IsActive,
            i.IsDefault,
            i.LastSyncAtUtc,
            i.DataSources.Select(d => new DataSourceStatusDto(
                d.Name,
                d.Type,
                Domain.Enums.ConnectionHealthStatus.NotConfigured,
                d.IsReadOnly,
                "Check diagnostics for live status.",
                0,
                DateTime.UtcNow
            )).ToList()
        )).ToList();

        return Ok(dtos);
    }

    [HttpPost("instances")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(SitecoreInstanceSummaryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateInstance([FromBody] CreateSitecoreInstanceRequest request, CancellationToken ct)
    {
        var instance = new SitecoreInstance
        {
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            Environment = request.Environment,
            ProviderType = request.ProviderType,
            SitecoreVersion = request.SitecoreVersion,
            IsActive = true,
            IsDefault = false
        };

        instance.DataSources.Add(new DataSource { Name = "Sitecore Reporting DB", Type = DataSourceType.ReportingDb, IsReadOnly = true });
        instance.DataSources.Add(new DataSource { Name = "Sitecore Master DB", Type = DataSourceType.MasterDb, IsReadOnly = true });
        instance.DataSources.Add(new DataSource { Name = "Sitecore Web DB", Type = DataSourceType.WebDb, IsReadOnly = true });
        instance.DataSources.Add(new DataSource { Name = "Sitecore xConnect", Type = DataSourceType.XConnect, IsReadOnly = true });

        _dbContext.SitecoreInstances.Add(instance);
        await _dbContext.SaveChangesAsync(ct);

        var dto = new SitecoreInstanceSummaryDto(
            instance.Id,
            instance.Name,
            instance.Description,
            instance.Environment,
            instance.ProviderType,
            instance.SitecoreVersion,
            instance.IsActive,
            instance.IsDefault,
            instance.LastSyncAtUtc,
            instance.DataSources.Select(d => new DataSourceStatusDto(
                d.Name, d.Type, ConnectionHealthStatus.NotConfigured, d.IsReadOnly, "Pending configuration.", 0, DateTime.UtcNow
            )).ToList()
        );

        return CreatedAtAction(nameof(GetInstances), dto);
    }

    [HttpPost("sync")]
    public async Task<IActionResult> TriggerSync([FromQuery] Guid? instanceId = null, CancellationToken ct = default)
    {
        var history = await _syncService.RunSyncAsync(instanceId, ct);
        return Ok(new
        {
            history.Id,
            history.Status,
            history.RecordsProcessed,
            history.ErrorMessage,
            history.StartedAtUtc,
            history.CompletedAtUtc
        });
    }

    [HttpGet("instances/{id:guid}/connections")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetInstanceConnections(Guid id, CancellationToken ct)
    {
        var instance = await _dbContext.SitecoreInstances
            .AsNoTracking()
            .Include(i => i.DataSources)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (instance is null) return NotFound();

        var masterCfg = _connectionResolver.UnprotectConfig(
            instance.DataSources.FirstOrDefault(d => d.Type == DataSourceType.MasterDb)?.EncryptedConnectionConfig);
        var webCfg = _connectionResolver.UnprotectConfig(
            instance.DataSources.FirstOrDefault(d => d.Type == DataSourceType.WebDb)?.EncryptedConnectionConfig);
        var repCfg = _connectionResolver.UnprotectConfig(
            instance.DataSources.FirstOrDefault(d => d.Type == DataSourceType.ReportingDb)?.EncryptedConnectionConfig);
        var xcCfg = _connectionResolver.UnprotectConfig(
            instance.DataSources.FirstOrDefault(d => d.Type == DataSourceType.XConnect)?.EncryptedConnectionConfig);

        var envFallback = instance.IsDefault ? SitecoreConnectionResolver.FromConfiguration(_configuration) : null;

        var masterCs = masterCfg?.ConnectionString ?? envFallback?.MasterConnectionString ?? string.Empty;
        var webCs = webCfg?.ConnectionString ?? envFallback?.WebConnectionString ?? string.Empty;
        var repCs = repCfg?.ConnectionString ?? envFallback?.ReportingConnectionString ?? string.Empty;
        var refCs = repCfg?.ReferenceDataConnectionString ?? envFallback?.ReferenceDataConnectionString ?? string.Empty;
        var xcUrl = xcCfg?.EndpointUrl ?? envFallback?.XConnectUrl ?? string.Empty;
        var xcThumb = xcCfg?.CertificateThumbprint ?? envFallback?.XConnectCertThumbprint ?? string.Empty;
        var rootPath = masterCfg?.ContentRootPath ?? envFallback?.ContentRootPath ?? string.Empty;
        var exNames = masterCfg?.ExcludedItemNames ?? envFallback?.ExcludedItemNames ?? string.Empty;
        var exTemplates = masterCfg?.ExcludedTemplatePatterns ?? envFallback?.ExcludedTemplatePatterns ?? string.Empty;

        return Ok(new
        {
            instanceId = instance.Id,
            hasMaster = !string.IsNullOrWhiteSpace(masterCs),
            hasWeb = !string.IsNullOrWhiteSpace(webCs),
            hasReporting = !string.IsNullOrWhiteSpace(repCs),
            hasReferenceData = !string.IsNullOrWhiteSpace(refCs),
            masterConnectionString = masterCs,
            webConnectionString = webCs,
            reportingConnectionString = repCs,
            referenceDataConnectionString = refCs,
            xConnectUrl = xcUrl,
            xConnectCertThumbprint = xcThumb,
            hasXConnectPfx = !string.IsNullOrWhiteSpace(xcCfg?.CertificateBase64),
            contentRootPath = rootPath,
            excludedItemNames = exNames,
            excludedTemplatePatterns = exTemplates
        });
    }

    [HttpPut("instances/{id:guid}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateInstance(
        Guid id,
        [FromBody] CreateSitecoreInstanceRequest request,
        CancellationToken ct)
    {
        var instance = await _dbContext.SitecoreInstances.FirstOrDefaultAsync(i => i.Id == id, ct);
        if (instance is null) return NotFound();

        instance.Name = request.Name.Trim();
        instance.Description = request.Description.Trim();
        instance.Environment = request.Environment;
        instance.ProviderType = request.ProviderType;
        instance.SitecoreVersion = request.SitecoreVersion;

        await _dbContext.SaveChangesAsync(ct);
        return Ok(new { updated = true, id = instance.Id });
    }

    [HttpPut("instances/{id:guid}/connections")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateInstanceConnections(
        Guid id,
        [FromBody] UpdateInstanceConnectionsRequest request,
        CancellationToken ct)
    {
        var instance = await _dbContext.SitecoreInstances
            .Include(i => i.DataSources)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (instance is null) return NotFound();

        UpsertDataSource(instance, DataSourceType.MasterDb, "Sitecore Master DB", existing =>
            new SitecoreConnectionResolver.StoredDataSourceConfig(
                ConnectionString: request.MasterConnectionString ?? existing?.ConnectionString,
                ContentRootPath: request.ContentRootPath ?? existing?.ContentRootPath,
                ExcludedItemNames: request.ExcludedItemNames ?? existing?.ExcludedItemNames,
                ExcludedTemplatePatterns: request.ExcludedTemplatePatterns ?? existing?.ExcludedTemplatePatterns));

        UpsertDataSource(instance, DataSourceType.WebDb, "Sitecore Web DB", existing =>
            new SitecoreConnectionResolver.StoredDataSourceConfig(
                ConnectionString: request.WebConnectionString ?? existing?.ConnectionString));

        UpsertDataSource(instance, DataSourceType.ReportingDb, "Sitecore Reporting DB", existing =>
            new SitecoreConnectionResolver.StoredDataSourceConfig(
                ConnectionString: request.ReportingConnectionString ?? existing?.ConnectionString,
                ReferenceDataConnectionString: request.ReferenceDataConnectionString ?? existing?.ReferenceDataConnectionString));

        UpsertDataSource(instance, DataSourceType.XConnect, "Sitecore xConnect", existing =>
            new SitecoreConnectionResolver.StoredDataSourceConfig(
                EndpointUrl: request.XConnectUrl ?? existing?.EndpointUrl,
                CertificateThumbprint: request.XConnectCertThumbprint ?? existing?.CertificateThumbprint,
                CertificateBase64: request.XConnectCertBase64 ?? existing?.CertificateBase64,
                CertificatePassword: request.XConnectCertPassword ?? existing?.CertificatePassword));

        await _dbContext.SaveChangesAsync(ct);
        return Ok(new { saved = true, instanceId = instance.Id });
    }

    [HttpPost("instances/{id:guid}/default")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> SetDefaultInstance(Guid id, CancellationToken ct)
    {
        var instances = await _dbContext.SitecoreInstances.ToListAsync(ct);
        var target = instances.FirstOrDefault(i => i.Id == id);
        if (target is null) return NotFound();

        foreach (var inst in instances)
        {
            inst.IsDefault = inst.Id == id;
        }

        await _dbContext.SaveChangesAsync(ct);
        return Ok(new { defaultInstanceId = id });
    }

    [HttpPost("instances/test-connection")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> TestConnection([FromBody] UpdateInstanceConnectionsRequest request, CancellationToken ct)
    {
        var checks = new List<object>();

        checks.Add(await TestSqlAsync("Master DB", request.MasterConnectionString, ct));
        checks.Add(await TestSqlAsync("Web DB", request.WebConnectionString, ct));
        checks.Add(await TestSqlAsync("Reporting DB", request.ReportingConnectionString, ct));
        if (!string.IsNullOrWhiteSpace(request.ReferenceDataConnectionString))
        {
            checks.Add(await TestSqlAsync("ReferenceData DB", request.ReferenceDataConnectionString, ct));
        }
        checks.Add(await TestXConnectAsync(request, ct));

        return Ok(new { results = checks });
    }

    private void UpsertDataSource(
        SitecoreInstance instance,
        DataSourceType type,
        string defaultName,
        Func<SitecoreConnectionResolver.StoredDataSourceConfig?, SitecoreConnectionResolver.StoredDataSourceConfig> buildConfig)
    {
        var ds = instance.DataSources.FirstOrDefault(d => d.Type == type);
        if (ds is null)
        {
            ds = new DataSource { Name = defaultName, Type = type, IsReadOnly = true, IsEnabled = true };
            instance.DataSources.Add(ds);
        }

        var existing = _connectionResolver.UnprotectConfig(ds.EncryptedConnectionConfig);
        var updated = buildConfig(existing);
        ds.EncryptedConnectionConfig = _connectionResolver.ProtectConfig(updated);
    }

    private static async Task<object> TestSqlAsync(string name, string? cs, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(cs))
        {
            return new { name, status = "NotConfigured", latencyMs = 0L, message = "Connection string not provided." };
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var builder = new SqlConnectionStringBuilder(cs)
            {
                ApplicationIntent = ApplicationIntent.ReadOnly,
                ConnectTimeout = 5
            };
            await using var conn = new SqlConnection(builder.ConnectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand("SELECT 1;", conn) { CommandTimeout = 5 };
            await cmd.ExecuteScalarAsync(ct);
            sw.Stop();
            return new { name, status = "Healthy", latencyMs = sw.ElapsedMilliseconds, message = "Connected (Read-Only)." };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new { name, status = "Unreachable", latencyMs = sw.ElapsedMilliseconds, message = ex.Message };
        }
    }

    private async Task<object> TestXConnectAsync(UpdateInstanceConnectionsRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.XConnectUrl))
        {
            return new { name = "xConnect OData", status = "NotConfigured", latencyMs = 0L, message = "xConnect URL not provided." };
        }

        var sw = Stopwatch.StartNew();
        try
        {
            var settings = new SitecoreConnectionSettings(
                null, null, null, null,
                request.XConnectUrl,
                request.XConnectCertThumbprint,
                request.XConnectCertBase64,
                request.XConnectCertPassword,
                null, null, null);

            using var client = SitecoreXConnectProvider.CreateClient(settings, _configuration);
            var url = $"{request.XConnectUrl.TrimEnd('/')}/odata/$metadata";
            using var resp = await client.GetAsync(url, ct);
            sw.Stop();
            return resp.IsSuccessStatusCode
                ? new { name = "xConnect OData", status = "Healthy", latencyMs = sw.ElapsedMilliseconds, message = $"HTTP {(int)resp.StatusCode} OK" }
                : new { name = "xConnect OData", status = "Degraded", latencyMs = sw.ElapsedMilliseconds, message = $"HTTP {(int)resp.StatusCode}" };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new { name = "xConnect OData", status = "Unreachable", latencyMs = sw.ElapsedMilliseconds, message = ex.Message };
        }
    }
}

public record UpdateInstanceConnectionsRequest(
    string? MasterConnectionString = null,
    string? WebConnectionString = null,
    string? ReportingConnectionString = null,
    string? ReferenceDataConnectionString = null,
    string? XConnectUrl = null,
    string? XConnectCertThumbprint = null,
    string? XConnectCertBase64 = null,
    string? XConnectCertPassword = null,
    string? ContentRootPath = null,
    string? ExcludedItemNames = null,
    string? ExcludedTemplatePatterns = null);
