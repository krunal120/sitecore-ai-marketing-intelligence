using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Persistence;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

public interface ISitecoreSyncService
{
    Task<AnalyticsSyncHistory> RunSyncAsync(Guid? instanceId = null, CancellationToken ct = default);
}

public class SitecoreSyncService : ISitecoreSyncService
{
    private readonly AppDbContext _dbContext;
    private readonly IAnalyticsProvider _analyticsProvider;
    private readonly ILogger<SitecoreSyncService> _logger;

    public SitecoreSyncService(
        AppDbContext dbContext,
        IAnalyticsProvider analyticsProvider,
        ILogger<SitecoreSyncService> logger)
    {
        _dbContext = dbContext;
        _analyticsProvider = analyticsProvider;
        _logger = logger;
    }

    public async Task<AnalyticsSyncHistory> RunSyncAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        var targetId = instanceId ?? await _dbContext.SitecoreInstances
            .Where(i => i.IsDefault)
            .Select(i => i.Id)
            .FirstOrDefaultAsync(ct);

        var history = new AnalyticsSyncHistory
        {
            SitecoreInstanceId = targetId,
            SourceType = DataSourceType.ReportingDb,
            Status = "Running",
            StartedAtUtc = DateTime.UtcNow
        };
        _dbContext.AnalyticsSyncHistory.Add(history);
        await _dbContext.SaveChangesAsync(ct);

        try
        {
            var (query, _) = DateRangeResolver.Resolve("last_30_days", null, null, targetId);
            var trends = await _analyticsProvider.GetEngagementTrendsAsync(query, ct);
            var pages = await _analyticsProvider.GetPagePerformanceAsync(query, 20, ct);

            history.Status = "Completed";
            history.RecordsProcessed = trends.Count + pages.Count;
            history.CompletedAtUtc = DateTime.UtcNow;

            var instance = await _dbContext.SitecoreInstances.FirstOrDefaultAsync(i => i.Id == targetId, ct);
            if (instance is not null)
            {
                instance.LastSyncAtUtc = DateTime.UtcNow;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sitecore sync failed for instance {InstanceId}", targetId);
            history.Status = "Failed";
            history.ErrorMessage = ex.Message;
            history.CompletedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(ct);
        return history;
    }
}
