using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Application.Services;

public static class DateRangeResolver
{
    public static (DateRangeQuery Query, string Label) Resolve(
        string? preset,
        DateTime? startDate,
        DateTime? endDate,
        Guid? sitecoreInstanceId = null)
    {
        var now = DateTime.UtcNow;
        var today = now.Date;

        return (preset?.ToLowerInvariant()) switch
        {
            "today" => (new DateRangeQuery(today, now, "today", sitecoreInstanceId), "Today"),
            "yesterday" => (new DateRangeQuery(today.AddDays(-1), today.AddTicks(-1), "yesterday", sitecoreInstanceId), "Yesterday"),
            "last_7_days" => (new DateRangeQuery(today.AddDays(-7), now, "last_7_days", sitecoreInstanceId), "Last 7 days"),
            "last_90_days" => (new DateRangeQuery(today.AddDays(-90), now, "last_90_days", sitecoreInstanceId), "Last 90 days"),
            "last_12_months" => (new DateRangeQuery(today.AddMonths(-12), now, "last_12_months", sitecoreInstanceId), "Last 12 months"),
            "custom" when startDate.HasValue && endDate.HasValue => (
                new DateRangeQuery(
                    DateTime.SpecifyKind(startDate.Value.Date, DateTimeKind.Utc),
                    DateTime.SpecifyKind(endDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc),
                    "custom",
                    sitecoreInstanceId),
                $"{startDate.Value:MMM d, yyyy} - {endDate.Value:MMM d, yyyy}"
            ),
            _ => (new DateRangeQuery(today.AddDays(-30), now, "last_30_days", sitecoreInstanceId), "Last 30 days")
        };
    }
}

public class AnalyticsService
{
    private readonly IAnalyticsProvider _analyticsProvider;

    public AnalyticsService(IAnalyticsProvider analyticsProvider)
    {
        _analyticsProvider = analyticsProvider;
    }

    public async Task<DashboardOverviewDto> GetDashboardOverviewAsync(
        string? preset,
        DateTime? startDate,
        DateTime? endDate,
        Guid? sitecoreInstanceId = null,
        CancellationToken ct = default)
    {
        var (query, label) = DateRangeResolver.Resolve(preset, startDate, endDate, sitecoreInstanceId);

        if (query.StartDateUtc > query.EndDateUtc)
        {
            throw new ArgumentException("StartDateUtc cannot be later than EndDateUtc.");
        }

        var kpisTask = _analyticsProvider.GetTrafficSummaryAsync(query, ct);
        var trendsTask = _analyticsProvider.GetEngagementTrendsAsync(query, ct);
        var pagesTask = _analyticsProvider.GetPagePerformanceAsync(query, 20, ct);
        var campaignsTask = _analyticsProvider.GetCampaignPerformanceAsync(query, ct);
        var sourcesTask = _analyticsProvider.GetTrafficSourcesAsync(query, ct);
        var devicesTask = _analyticsProvider.GetDeviceDistributionAsync(query, ct);
        var geoTask = _analyticsProvider.GetGeographicDistributionAsync(query, ct);
        var goalsTask = _analyticsProvider.GetGoalConversionsAsync(query, ct);

        await Task.WhenAll(kpisTask, trendsTask, pagesTask, campaignsTask, sourcesTask, devicesTask, geoTask, goalsTask);

        var allPages = await pagesTask;
        var topPages = allPages.OrderByDescending(p => p.Visits).Take(5).ToList();
        var underperformingPages = allPages
            .Where(p => p.Visits >= 100 && p.EngagementScore < 45)
            .OrderByDescending(p => p.Visits)
            .Take(5)
            .ToList();

        var limitations = new List<string>();
        if (_analyticsProvider.IsMockData)
        {
            limitations.Add("Displaying simulated mock analytics data for local development. Switch AnalyticsProvider to 'Sitecore' in Staging/Production.");
        }

        return new DashboardOverviewDto(
            ProviderName: _analyticsProvider.ProviderName,
            IsMockData: _analyticsProvider.IsMockData,
            ReportingPeriodLabel: label,
            StartDateUtc: query.StartDateUtc,
            EndDateUtc: query.EndDateUtc,
            Kpis: await kpisTask,
            TrafficTrends: await trendsTask,
            TopPages: topPages,
            UnderperformingPages: underperformingPages,
            TopCampaigns: (await campaignsTask).Take(5).ToList(),
            TrafficSources: await sourcesTask,
            DeviceDistribution: await devicesTask,
            GeographicDistribution: await geoTask,
            GoalConversions: await goalsTask,
            DataSourcesUsed: new[] { _analyticsProvider.ProviderName },
            Limitations: limitations
        );
    }
}
