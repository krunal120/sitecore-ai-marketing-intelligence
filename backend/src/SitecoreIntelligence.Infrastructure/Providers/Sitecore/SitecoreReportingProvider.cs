using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

/// <summary>
/// Strictly READ-ONLY Sitecore XP Reporting Database provider.
/// Queries Fact_* and DimensionKeys tables in the configured Sitecore Reporting database.
/// </summary>
public class SitecoreReportingProvider : IAnalyticsProvider
{
    private readonly IConfiguration _configuration;
    private readonly ISitecoreXConnectProvider _xConnectProvider;
    private readonly ILogger<SitecoreReportingProvider> _logger;
    private readonly ISitecoreConnectionResolver? _connectionResolver;

    public string ProviderName => "SitecoreReportingProvider (Read-Only)";
    public bool IsMockData => false;

    public SitecoreReportingProvider(
        IConfiguration configuration,
        ISitecoreXConnectProvider xConnectProvider,
        ILogger<SitecoreReportingProvider> logger,
        ISitecoreConnectionResolver? connectionResolver = null)
    {
        _configuration = configuration;
        _xConnectProvider = xConnectProvider;
        _logger = logger;
        _connectionResolver = connectionResolver;
    }

    private async Task<SitecoreConnectionSettings> ResolveSettingsAsync(Guid? instanceId, CancellationToken ct) =>
        _connectionResolver is not null
            ? await _connectionResolver.ResolveAsync(instanceId, ct)
            : SitecoreConnectionResolver.FromConfiguration(_configuration);

    private async Task<SqlConnection?> OpenReadOnlyAsync(CancellationToken ct, Guid? instanceId = null)
    {
        var settings = await ResolveSettingsAsync(instanceId, ct);
        var cs = settings.ReportingConnectionString;
        if (string.IsNullOrWhiteSpace(cs))
        {
            return null;
        }

        var builder = new SqlConnectionStringBuilder(cs)
        {
            ApplicationIntent = ApplicationIntent.ReadOnly
        };
        var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);
        return conn;
    }

    public async Task<KpiComparisonDto> GetTrafficSummaryAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var span = query.EndDateUtc - query.StartDateUtc;
        var prevEnd = query.StartDateUtc.AddTicks(-1);
        var prevStart = prevEnd - span;

        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null)
            {
                return BuildUnavailableKpis("Sitecore:ReportingConnectionString is not configured.");
            }

            var current = await QuerySystemTotalsAsync(conn, query.StartDateUtc, query.EndDateUtc, ct);
            var previous = await QuerySystemTotalsAsync(conn, prevStart, prevEnd, ct);

            var currConv = await QueryTotalConversionsAsync(conn, query.StartDateUtc, query.EndDateUtc, ct);
            var prevConv = await QueryTotalConversionsAsync(conn, prevStart, prevEnd, ct);

            var currBounces = await QueryTotalBouncesAsync(conn, query.StartDateUtc, query.EndDateUtc, ct);
            var prevBounces = await QueryTotalBouncesAsync(conn, prevStart, prevEnd, ct);

            var currUnique = await _xConnectProvider.GetUniqueVisitorsCountAsync(query, ct);
            var prevUnique = currUnique.HasValue
                ? await _xConnectProvider.GetUniqueVisitorsCountAsync(new DateRangeQuery(prevStart, prevEnd, "previous_period", query.SitecoreInstanceId), ct)
                : null;

            var avgEng = current.Visits > 0 ? Math.Round((double)current.EngagementValue / current.Visits, 2) : 0;
            var prevAvgEng = previous.Visits > 0 ? Math.Round((double)previous.EngagementValue / previous.Visits, 2) : 0;

            var bounceRate = current.Visits > 0 ? Math.Round((double)currBounces / current.Visits * 100, 2) : 0;
            var prevBounceRate = previous.Visits > 0 ? Math.Round((double)prevBounces / previous.Visits * 100, 2) : 0;

            var convRate = current.Visits > 0 ? Math.Round((double)currConv / current.Visits * 100, 2) : 0;
            var prevConvRate = previous.Visits > 0 ? Math.Round((double)prevConv / previous.Visits * 100, 2) : 0;

            return new KpiComparisonDto(
                TotalVisits: new MetricValue<long>(current.Visits, true),
                VisitsChangePercent: CalcPctChange(current.Visits, previous.Visits),
                UniqueVisitors: currUnique.HasValue
                    ? new MetricValue<long>(currUnique.Value, true)
                    : new MetricValue<long>(null, false, "Configure xConnect URL & certificate to retrieve unique visitor counts."),
                UniqueVisitorsChangePercent: (currUnique.HasValue && prevUnique.HasValue) ? CalcPctChange(currUnique.Value, prevUnique.Value) : null,
                PageViews: new MetricValue<long>(current.PageViews, true),
                PageViewsChangePercent: CalcPctChange(current.PageViews, previous.PageViews),
                AvgEngagementScore: new MetricValue<double>(avgEng, true),
                AvgEngagementChangePercent: CalcPctChange(avgEng, prevAvgEng),
                BounceRatePercent: new MetricValue<double>(bounceRate, true),
                BounceRateChangePercent: CalcPctChange(bounceRate, prevBounceRate),
                GoalConversions: new MetricValue<long>(currConv, true),
                GoalConversionsChangePercent: CalcPctChange(currConv, prevConv),
                ConversionRatePercent: new MetricValue<double>(convRate, true),
                ConversionRateChangePercent: CalcPctChange(convRate, prevConvRate)
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore Reporting DB for traffic summary.");
            return BuildUnavailableKpis($"Reporting DB query failed: {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<TrafficTrendPointDto>> GetEngagementTrendsAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<TrafficTrendPointDto>();

            const string sql = """
                SELECT sm.MetricDate,
                       sm.Visits,
                       sm.PageViews,
                       ISNULL(gm.Conversions, 0) AS Conversions,
                       sm.EngagementValue
                FROM (
                    SELECT CAST([Date] AS date) AS MetricDate,
                           SUM(CAST(TotalVisits AS bigint)) AS Visits,
                           SUM(CAST(TotalPageviews AS bigint)) AS PageViews,
                           SUM(CAST(TotalEngagementValue AS bigint)) AS EngagementValue
                    FROM dbo.Fact_SystemMetrics
                    WHERE [Date] >= @StartDate AND [Date] <= @EndDate
                    GROUP BY CAST([Date] AS date)
                ) sm
                LEFT JOIN (
                    SELECT CAST([Date] AS date) AS MetricDate,
                           SUM(CAST(Conversions AS bigint)) AS Conversions
                    FROM dbo.Fact_GoalMetrics
                    WHERE [Date] >= @StartDate AND [Date] <= @EndDate
                    GROUP BY CAST([Date] AS date)
                ) gm ON sm.MetricDate = gm.MetricDate
                ORDER BY sm.MetricDate ASC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var list = new List<TrafficTrendPointDto>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var date = reader.GetDateTime(0).ToString("yyyy-MM-dd");
                var visits = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
                var pageViews = reader.IsDBNull(2) ? 0 : reader.GetInt64(2);
                var conversions = reader.IsDBNull(3) ? 0 : reader.GetInt64(3);
                var eng = reader.IsDBNull(4) ? 0 : reader.GetInt64(4);
                var avgEng = visits > 0 ? Math.Round((double)eng / visits, 1) : 0;

                list.Add(new TrafficTrendPointDto(date, visits, pageViews, conversions, avgEng));
            }
            return list;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore engagement trends.");
            return Array.Empty<TrafficTrendPointDto>();
        }
    }

    public async Task<IReadOnlyList<PagePerformanceDto>> GetPagePerformanceAsync(DateRangeQuery query, int top = 20, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<PagePerformanceDto>();

            const string sql = """
                SELECT TOP (@Top)
                       dk.DimensionKey AS PageUrl,
                       SUM(CAST(p.Visits AS bigint)) AS Visits,
                       SUM(CAST(p.Pageviews AS bigint)) AS Pageviews,
                       SUM(CAST(p.TimeOnPage AS bigint)) AS TimeOnPage,
                       SUM(CAST(p.Bounces AS bigint)) AS Bounces,
                       SUM(CAST(p.[Value] AS bigint)) AS EngagementValue,
                       SUM(CAST(p.Conversions AS bigint)) AS Conversions
                FROM dbo.Fact_PageByUrlMetrics p
                INNER JOIN dbo.DimensionKeys dk ON p.DimensionKeyId = dk.DimensionKeyId
                WHERE p.[Date] >= @StartDate AND p.[Date] <= @EndDate
                  AND LOWER(dk.DimensionKey) NOT LIKE '/sitecore/%'
                  AND LOWER(dk.DimensionKey) NOT LIKE '/api/sitecore/%'
                  AND LOWER(dk.DimensionKey) NOT LIKE '/fieldtracking/%'
                  AND LOWER(dk.DimensionKey) NOT LIKE '/formbuilder%'
                GROUP BY dk.DimensionKey
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@Top", Math.Clamp(top, 1, 100));
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var list = new List<PagePerformanceDto>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var url = reader.IsDBNull(0) ? "/" : reader.GetString(0);
                var visits = reader.IsDBNull(1) ? 0 : reader.GetInt64(1);
                var pageviews = reader.IsDBNull(2) ? 0 : reader.GetInt64(2);
                var timeOnPage = reader.IsDBNull(3) ? 0 : reader.GetInt64(3);
                var bounces = reader.IsDBNull(4) ? 0 : reader.GetInt64(4);
                var engVal = reader.IsDBNull(5) ? 0 : reader.GetInt64(5);
                var conversions = reader.IsDBNull(6) ? 0 : reader.GetInt64(6);

                var avgTime = visits > 0 ? Math.Round((double)timeOnPage / visits, 1) : 0;
                var bounceRate = visits > 0 ? Math.Round((double)bounces / visits * 100, 1) : 0;
                var engScore = visits > 0 ? Math.Round((double)engVal / visits, 1) : 0;

                list.Add(new PagePerformanceDto(url, url, url, visits, pageviews, avgTime, bounceRate, engScore, conversions, bounceRate));
            }
            return list;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore page performance.");
            return Array.Empty<PagePerformanceDto>();
        }
    }

    public async Task<IReadOnlyList<CampaignPerformanceDto>> GetCampaignPerformanceAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<CampaignPerformanceDto>();

            const string sql = """
                SELECT TOP (25)
                       dk.DimensionKey AS CampaignKey,
                       SUM(CAST(c.Visits AS bigint)) AS Visits,
                       SUM(CAST(c.[Value] AS bigint)) AS EngagementValue,
                       SUM(CAST(c.Conversions AS bigint)) AS Conversions
                FROM dbo.Fact_CampaignMetrics c
                INNER JOIN dbo.DimensionKeys dk ON c.DimensionKeyId = dk.DimensionKeyId
                WHERE c.[Date] >= @StartDate AND c.[Date] <= @EndDate
                GROUP BY dk.DimensionKey
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Key, long Visits, long EngVal, long Conversions)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
                    reader.IsDBNull(3) ? 0 : reader.GetInt64(3)
                ));
            }

            var nameMap = await ResolveItemNamesFromMasterAsync(raw.Select(r => r.Key), ct);
            return raw.Select(r =>
            {
                var engScore = r.Visits > 0 ? Math.Round((double)r.EngVal / r.Visits, 1) : 0;
                var convRate = r.Visits > 0 ? Math.Round((double)r.Conversions / r.Visits * 100, 2) : 0;
                var displayName = nameMap.TryGetValue(r.Key, out var n) ? CleanCampaignName(n) : r.Key;
                return new CampaignPerformanceDto(r.Key, displayName, "Sitecore Campaign", r.Visits, engScore, r.Conversions, convRate);
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore campaign performance.");
            return Array.Empty<CampaignPerformanceDto>();
        }
    }

    public async Task<IReadOnlyList<GoalConversionDto>> GetGoalConversionsAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<GoalConversionDto>();

            const string sql = """
                SELECT TOP (25)
                       dk.DimensionKey AS GoalKey,
                       SUM(CAST(g.Conversions AS bigint)) AS Conversions,
                       SUM(CAST(g.Visits AS bigint)) AS Visits,
                       SUM(CAST(g.[Value] AS bigint)) AS EngagementValue
                FROM dbo.Fact_GoalMetrics g
                INNER JOIN dbo.DimensionKeys dk ON g.DimensionKeyId = dk.DimensionKeyId
                WHERE g.[Date] >= @StartDate AND g.[Date] <= @EndDate
                GROUP BY dk.DimensionKey
                ORDER BY Conversions DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Key, long Conversions, long Visits, long EngVal)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
                    reader.IsDBNull(3) ? 0 : reader.GetInt64(3)
                ));
            }

            var nameMap = await ResolveItemNamesFromMasterAsync(raw.Select(r => r.Key), ct);
            return raw.Select(r =>
            {
                var rate = r.Visits > 0 ? Math.Round((double)r.Conversions / r.Visits * 100, 2) : 0;
                var displayName = nameMap.TryGetValue(r.Key, out var n) ? n : r.Key;
                return new GoalConversionDto(r.Key, displayName, r.Conversions, rate, r.EngVal);
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore goal conversions.");
            return Array.Empty<GoalConversionDto>();
        }
    }

    public async Task<IReadOnlyList<TrafficSourceDto>> GetTrafficSourcesAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<TrafficSourceDto>();

            const string sql = """
                SELECT TOP (15)
                       dk.DimensionKey AS ChannelKey,
                       SUM(CAST(c.Visits AS bigint)) AS Visits,
                       SUM(CAST(c.Conversions AS bigint)) AS Conversions
                FROM dbo.Fact_ChannelMetrics c
                INNER JOIN dbo.DimensionKeys dk ON c.DimensionKeyId = dk.DimensionKeyId
                WHERE c.[Date] >= @StartDate AND c.[Date] <= @EndDate
                GROUP BY dk.DimensionKey
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Channel, long Visits, long Conversions)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2)
                ));
            }

            var total = raw.Sum(r => r.Visits);
            var nameMap = await ResolveItemNamesFromMasterAsync(raw.Select(r => r.Channel), ct, preferLeafName: true);
            return raw.Select(r =>
            {
                var displayName = nameMap.TryGetValue(r.Channel, out var n) ? n : r.Channel;
                return new TrafficSourceDto(
                    displayName,
                    displayName,
                    r.Visits,
                    total > 0 ? Math.Round((double)r.Visits / total * 100, 1) : 0,
                    r.Conversions,
                    r.Visits > 0 ? Math.Round((double)r.Conversions / r.Visits * 100, 2) : 0
                );
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore traffic sources.");
            return Array.Empty<TrafficSourceDto>();
        }
    }

    public async Task<IReadOnlyList<DeviceDistributionDto>> GetDeviceDistributionAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<DeviceDistributionDto>();

            const string sql = """
                SELECT dk.DimensionKey AS DeviceType,
                       SUM(CAST(d.Visits AS bigint)) AS Visits
                FROM dbo.Fact_DeviceTypeMetrics d
                INNER JOIN dbo.DimensionKeys dk ON d.DimensionKeyId = dk.DimensionKeyId
                WHERE d.[Date] >= @StartDate AND d.[Date] <= @EndDate
                GROUP BY dk.DimensionKey
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Device, long Visits)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((reader.GetString(0), reader.IsDBNull(1) ? 0 : reader.GetInt64(1)));
            }

            var total = raw.Sum(r => r.Visits);
            return raw.Select(r => new DeviceDistributionDto(
                r.Device,
                r.Visits,
                total > 0 ? Math.Round((double)r.Visits / total * 100, 1) : 0
            )).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore device distribution.");
            return Array.Empty<DeviceDistributionDto>();
        }
    }

    public async Task<IReadOnlyList<GeographicDistributionDto>> GetGeographicDistributionAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<GeographicDistributionDto>();

            const string sql = """
                SELECT TOP (15)
                       dk.DimensionKey AS CountryKey,
                       SUM(CAST(c.Visits AS bigint)) AS Visits,
                       SUM(CAST(c.Conversions AS bigint)) AS Conversions
                FROM dbo.Fact_CountryMetrics c
                INNER JOIN dbo.DimensionKeys dk ON c.DimensionKeyId = dk.DimensionKeyId
                WHERE c.[Date] >= @StartDate AND c.[Date] <= @EndDate
                GROUP BY dk.DimensionKey
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Country, long Visits, long Conversions)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2)
                ));
            }

            var total = raw.Sum(r => r.Visits);
            return raw.Select(r => new GeographicDistributionDto(
                r.Country,
                r.Country.Length <= 3 ? r.Country.ToUpperInvariant() : r.Country[..2].ToUpperInvariant(),
                r.Visits,
                total > 0 ? Math.Round((double)r.Visits / total * 100, 1) : 0,
                r.Conversions
            )).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore geographic distribution.");
            return Array.Empty<GeographicDistributionDto>();
        }
    }

    public async Task<IReadOnlyList<AudienceSegmentSummaryDto>> GetAudienceSummaryAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        try
        {
            await using var conn = await OpenReadOnlyAsync(ct);
            if (conn is null) return Array.Empty<AudienceSegmentSummaryDto>();

            const string sql = """
                SELECT TOP (20)
                       CAST(sr.SegmentId AS nvarchar(36)) AS SegmentId,
                       SUM(CAST(sm.Visits AS bigint)) AS Visits,
                       SUM(CAST(sm.[Value] AS bigint)) AS EngagementValue,
                       SUM(CAST(sm.Conversions AS bigint)) AS Conversions
                FROM dbo.Fact_SegmentMetrics sm
                INNER JOIN dbo.SegmentRecords sr ON sm.SegmentRecordId = sr.SegmentRecordId
                WHERE sr.[Date] >= @StartDate AND sr.[Date] <= @EndDate
                GROUP BY sr.SegmentId
                ORDER BY Visits DESC;
                """;

            await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
            cmd.Parameters.AddWithValue("@StartDate", query.StartDateUtc);
            cmd.Parameters.AddWithValue("@EndDate", query.EndDateUtc);

            var raw = new List<(string Id, long Visits, long Eng, long Conv)>();
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                raw.Add((
                    reader.GetString(0),
                    reader.IsDBNull(1) ? 0 : reader.GetInt64(1),
                    reader.IsDBNull(2) ? 0 : reader.GetInt64(2),
                    reader.IsDBNull(3) ? 0 : reader.GetInt64(3)
                ));
            }

            var total = raw.Sum(r => r.Visits);
            var nameMap = await ResolveItemNamesFromMasterAsync(raw.Select(r => r.Id), ct);
            var results = new List<AudienceSegmentSummaryDto>();

            foreach (var r in raw)
            {
                // Include Sitecore segments that have a resolved name (e.g., "All")
                if (nameMap.TryGetValue(r.Id, out var resolvedName))
                {
                    results.Add(new AudienceSegmentSummaryDto(
                        r.Id,
                        resolvedName,
                        "Sitecore Reporting SegmentRecord",
                        IsSitecoreNativeSegment: true,
                        VisitorCount: r.Visits,
                        SharePercent: total > 0 ? Math.Round((double)r.Visits / total * 100, 1) : 0,
                        AvgEngagementScore: r.Visits > 0 ? Math.Round((double)r.Eng / r.Visits, 1) : 0,
                        ConversionRatePercent: r.Visits > 0 ? Math.Round((double)r.Conv / r.Visits * 100, 2) : 0
                    ));
                }
            }

            // Add real AI Behavioral Clusters derived from live Reporting DB channels & devices
            var channels = await GetTrafficSourcesAsync(query, ct);
            var kpis = await GetTrafficSummaryAsync(query, ct);
            var totalVisits = kpis.TotalVisits.Value ?? 0;

            foreach (var ch in channels.Take(3))
            {
                results.Add(new AudienceSegmentSummaryDto(
                    $"ai-ch-{ch.Source.ToLowerInvariant().Replace(' ', '-')}",
                    $"{ch.Source} Visitors",
                    $"Arrived via {ch.Source} acquisition channel",
                    IsSitecoreNativeSegment: false,
                    VisitorCount: ch.Visits,
                    SharePercent: ch.SharePercent,
                    AvgEngagementScore: kpis.AvgEngagementScore.Value ?? 0,
                    ConversionRatePercent: ch.ConversionRatePercent
                ));
            }

            var devices = await GetDeviceDistributionAsync(query, ct);
            foreach (var dev in devices.Take(3))
            {
                results.Add(new AudienceSegmentSummaryDto(
                    $"ai-dev-{dev.DeviceType.ToLowerInvariant().Replace(' ', '-')}",
                    $"{dev.DeviceType} Users",
                    $"Sessions on {dev.DeviceType} devices",
                    IsSitecoreNativeSegment: false,
                    VisitorCount: dev.Visits,
                    SharePercent: dev.SharePercent,
                    AvgEngagementScore: kpis.AvgEngagementScore.Value ?? 0,
                    ConversionRatePercent: totalVisits > 0 && kpis.ConversionRatePercent.Value.HasValue
                        ? kpis.ConversionRatePercent.Value.Value
                        : 0
                ));
            }

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore segments.");
            return Array.Empty<AudienceSegmentSummaryDto>();
        }
    }

    public async Task<PeriodComparisonDto> CompareReportingPeriodsAsync(
        DateRangeQuery currentPeriod,
        DateRangeQuery previousPeriod,
        string currentLabel,
        string previousLabel,
        CancellationToken ct = default)
    {
        var curr = await GetTrafficSummaryAsync(currentPeriod, ct);
        var prev = await GetTrafficSummaryAsync(previousPeriod, ct);

        static PeriodComparisonItemDto Build(string name, double? c, double? p, bool avail)
        {
            if (!avail || !c.HasValue || !p.HasValue)
                return new PeriodComparisonItemDto(name, c, p, null, null, false);
            return new PeriodComparisonItemDto(name, c, p, Math.Round(c.Value - p.Value, 2), CalcPctChange(c.Value, p.Value), true);
        }

        var metrics = new List<PeriodComparisonItemDto>
        {
            Build("Total Visits", curr.TotalVisits.Value, prev.TotalVisits.Value, curr.TotalVisits.IsAvailable && prev.TotalVisits.IsAvailable),
            Build("Page Views", curr.PageViews.Value, prev.PageViews.Value, curr.PageViews.IsAvailable && prev.PageViews.IsAvailable),
            Build("Avg Engagement Score", curr.AvgEngagementScore.Value, prev.AvgEngagementScore.Value, curr.AvgEngagementScore.IsAvailable && prev.AvgEngagementScore.IsAvailable),
            Build("Bounce Rate (%)", curr.BounceRatePercent.Value, prev.BounceRatePercent.Value, curr.BounceRatePercent.IsAvailable && prev.BounceRatePercent.IsAvailable),
            Build("Goal Conversions", curr.GoalConversions.Value, prev.GoalConversions.Value, curr.GoalConversions.IsAvailable && prev.GoalConversions.IsAvailable),
            Build("Conversion Rate (%)", curr.ConversionRatePercent.Value, prev.ConversionRatePercent.Value, curr.ConversionRatePercent.IsAvailable && prev.ConversionRatePercent.IsAvailable)
        };

        return new PeriodComparisonDto(currentLabel, previousLabel, metrics);
    }

    private static async Task<(long Visits, long PageViews, long EngagementValue)> QuerySystemTotalsAsync(
        SqlConnection conn, DateTime start, DateTime end, CancellationToken ct)
    {
        const string sql = """
            SELECT ISNULL(SUM(CAST(TotalVisits AS bigint)), 0),
                   ISNULL(SUM(CAST(TotalPageviews AS bigint)), 0),
                   ISNULL(SUM(CAST(TotalEngagementValue AS bigint)), 0)
            FROM dbo.Fact_SystemMetrics
            WHERE [Date] >= @StartDate AND [Date] <= @EndDate;
            """;
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        cmd.Parameters.AddWithValue("@StartDate", start);
        cmd.Parameters.AddWithValue("@EndDate", end);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (await reader.ReadAsync(ct))
        {
            return (reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2));
        }
        return (0, 0, 0);
    }

    private static async Task<long> QueryTotalConversionsAsync(SqlConnection conn, DateTime start, DateTime end, CancellationToken ct)
    {
        const string sql = """
            SELECT ISNULL(SUM(CAST(Conversions AS bigint)), 0)
            FROM dbo.Fact_GoalMetrics
            WHERE [Date] >= @StartDate AND [Date] <= @EndDate;
            """;
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        cmd.Parameters.AddWithValue("@StartDate", start);
        cmd.Parameters.AddWithValue("@EndDate", end);
        var val = await cmd.ExecuteScalarAsync(ct);
        return val is long l ? l : Convert.ToInt64(val ?? 0);
    }

    private static async Task<long> QueryTotalBouncesAsync(SqlConnection conn, DateTime start, DateTime end, CancellationToken ct)
    {
        const string sql = """
            SELECT ISNULL(SUM(CAST(Bounces AS bigint)), 0)
            FROM dbo.Fact_PageMetrics
            WHERE [Date] >= @StartDate AND [Date] <= @EndDate;
            """;
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        cmd.Parameters.AddWithValue("@StartDate", start);
        cmd.Parameters.AddWithValue("@EndDate", end);
        var val = await cmd.ExecuteScalarAsync(ct);
        return val is long l ? l : Convert.ToInt64(val ?? 0);
    }

    private static readonly Dictionary<Guid, string> KnownSitecoreChannelNames = new()
    {
        [Guid.Parse("d07286fa-67ce-4d66-8783-0140b8b91ef1")] = "Online",
        [Guid.Parse("42b67b0e-70ba-4d6f-b9bc-41756a910358")] = "Direct",
        [Guid.Parse("b418e4f2-1013-4b42-a053-b6d4dca988bf")] = "Direct",
        [Guid.Parse("9114b6c2-450b-42e2-abe3-011f0b8ad520")] = "Email",
        [Guid.Parse("ddafb85b-1511-48b8-9374-2a8a1f371645")] = "Email",
        [Guid.Parse("c5b43c32-119b-41a6-a2b7-d9f818f4048f")] = "Paid",
        [Guid.Parse("397631b3-2392-458f-8e73-5a15d39f5990")] = "Paid Search",
        [Guid.Parse("8d39f9a3-6c05-4179-9e73-6c5f5d5e1c3a")] = "Referral",
        [Guid.Parse("f5f023c4-7383-404c-8d19-6f8b37198856")] = "Other Referral",
        [Guid.Parse("13d1c23f-441b-407f-880e-3386f233c79e")] = "Organic Social",
        [Guid.Parse("63188424-47b6-4b11-88a5-e20885a2648b")] = "Paid Social",
        [Guid.Parse("b3e0a4c7-1e8e-4e64-9a4e-33b0a33f6b72")] = "Email",
        [Guid.Parse("3a192a49-45a2-410d-84a2-8827651178c5")] = "Display",
        [Guid.Parse("3648772f-0cb9-4b90-9e65-a97b2c729008")] = "Offline",
        [Guid.Parse("cf4f6efb-4bd5-417b-b2ac-b38ed03fe9e2")] = "Offline",
        [Guid.Parse("a5d2d58e-8716-4aeb-bab5-6905aa148f9d")] = "Offline / Other"
    };

    private async Task<Dictionary<string, string>> ResolveItemNamesFromMasterAsync(
        IEnumerable<string> keys,
        CancellationToken ct,
        bool preferLeafName = false)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var settings = await ResolveSettingsAsync(null, ct);
        var masterCs = settings.MasterConnectionString;
        var refDataCs = settings.ReferenceDataConnectionString;
        if (string.IsNullOrWhiteSpace(masterCs) && string.IsNullOrWhiteSpace(refDataCs))
        {
            return result;
        }

        var keyParts = new Dictionary<string, List<Guid>>(StringComparer.OrdinalIgnoreCase);
        var allGuids = new HashSet<Guid>();

        foreach (var k in keys)
        {
            var guids = new List<Guid>();
            foreach (var segment in k.Split('_', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Guid.TryParse(segment, out var g) && g != Guid.Empty)
                {
                    guids.Add(g);
                    allGuids.Add(g);
                }
            }
            if (guids.Count > 0)
            {
                keyParts[k] = guids;
            }
        }

        if (allGuids.Count == 0)
        {
            return result;
        }

        try
        {
            var idToName = new Dictionary<Guid, string>();
            if (!string.IsNullOrWhiteSpace(masterCs))
            {
                var builder = new SqlConnectionStringBuilder(masterCs) { ApplicationIntent = ApplicationIntent.ReadOnly };
                await using var conn = new SqlConnection(builder.ConnectionString);
                await conn.OpenAsync(ct);

                var paramNames = allGuids.Select((_, i) => $"@p{i}").ToList();
                var sql = $"SELECT ID, Name FROM dbo.Items WHERE ID IN ({string.Join(", ", paramNames)});";
                await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 10 };

                var idx = 0;
                foreach (var g in allGuids)
                {
                    cmd.Parameters.AddWithValue($"@p{idx++}", g);
                }

                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    var id = reader.GetGuid(0);
                    var name = reader.IsDBNull(1) ? string.Empty : reader.GetString(1);
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        idToName[id] = name;
                    }
                }
            }

            var missingGuids = allGuids.Where(g => !idToName.ContainsKey(g)).ToList();
            if (missingGuids.Count > 0 && !string.IsNullOrWhiteSpace(refDataCs))
            {
                try
                {
                    var refBuilder = new SqlConnectionStringBuilder(refDataCs) { ApplicationIntent = ApplicationIntent.ReadOnly };
                    await using var refConn = new SqlConnection(refBuilder.ConnectionString);
                    await refConn.OpenAsync(ct);

                    var refParams = missingGuids.Select((_, i) => $"@r{i}").ToList();
                    var refSql = $"SELECT ID, Moniker FROM xdb_refdata.Definitions WHERE ID IN ({string.Join(", ", refParams)}) AND IsActive = 1;";
                    await using var refCmd = new SqlCommand(refSql, refConn) { CommandTimeout = 10 };
                    for (var i = 0; i < missingGuids.Count; i++)
                    {
                        refCmd.Parameters.AddWithValue($"@r{i}", missingGuids[i]);
                    }

                    await using var refReader = await refCmd.ExecuteReaderAsync(ct);
                    while (await refReader.ReadAsync(ct))
                    {
                        var id = refReader.GetGuid(0);
                        var moniker = refReader.IsDBNull(1) ? string.Empty : refReader.GetString(1);
                        if (!string.IsNullOrWhiteSpace(moniker) && !Guid.TryParse(moniker, out _))
                        {
                            idToName[id] = moniker;
                        }
                    }
                }
                catch (Exception refEx)
                {
                    _logger.LogDebug(refEx, "ReferenceData fallback lookup skipped.");
                }
            }

            foreach (var kv in keyParts)
            {
                var resolved = kv.Value
                    .Select(id => idToName.TryGetValue(id, out var n) ? n : (KnownSitecoreChannelNames.TryGetValue(id, out var kn) ? kn : null))
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .Cast<string>()
                    .Distinct()
                    .ToList();

                if (resolved.Count > 0)
                {
                    result[kv.Key] = preferLeafName ? resolved[^1] : string.Join(" / ", resolved);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not resolve Sitecore item names from Master/ReferenceData DB; falling back to IDs.");
        }

        return result;
    }

    private static string CleanCampaignName(string name)
    {
        var cleaned = Regex.Replace(
            name,
            @"[-_\s]*[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$",
            string.Empty).Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? name : cleaned;
    }

    private static double? CalcPctChange(double current, double previous)
        => previous == 0 ? null : Math.Round((current - previous) / previous * 100, 2);

    private static KpiComparisonDto BuildUnavailableKpis(string reason)
    {
        var unavailLong = new MetricValue<long>(null, false, reason);
        var unavailDouble = new MetricValue<double>(null, false, reason);
        return new KpiComparisonDto(
            unavailLong, null,
            unavailLong, null,
            unavailLong, null,
            unavailDouble, null,
            unavailDouble, null,
            unavailLong, null,
            unavailDouble, null
        );
    }
}
