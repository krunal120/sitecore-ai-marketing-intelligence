using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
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

    public DataSourcesController(
        IAnalyticsDataSourceHealth healthService,
        ISitecoreSyncService syncService,
        AppDbContext dbContext)
    {
        _healthService = healthService;
        _syncService = syncService;
        _dbContext = dbContext;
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
}
