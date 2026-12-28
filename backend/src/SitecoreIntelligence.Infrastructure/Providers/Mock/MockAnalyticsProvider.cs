using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Mock;

public class MockAnalyticsProvider : IAnalyticsProvider
{
    public string ProviderName => "MockAnalyticsProvider (Simulated Sitecore XP 10.5)";
    public bool IsMockData => true;

    private static double GetDurationScale(DateRangeQuery query)
    {
        var days = Math.Max(1, (query.EndDateUtc.Date - query.StartDateUtc.Date).TotalDays + 1);
        return days / 30.0;
    }

    public Task<KpiComparisonDto> GetTrafficSummaryAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var totalVisits = (long)Math.Round(48_420 * scale);
        var uniqueVisitors = (long)Math.Round(34_180 * scale);
        var pageViews = (long)Math.Round(156_900 * scale);
        var goalConversions = (long)Math.Round(2_340 * scale);
        var conversionRate = totalVisits > 0 ? Math.Round((double)goalConversions / totalVisits * 100, 2) : 0;

        var result = new KpiComparisonDto(
            TotalVisits: new MetricValue<long>(totalVisits, true),
            VisitsChangePercent: 12.4,
            UniqueVisitors: new MetricValue<long>(uniqueVisitors, true),
            UniqueVisitorsChangePercent: 9.8,
            PageViews: new MetricValue<long>(pageViews, true),
            PageViewsChangePercent: 14.1,
            AvgEngagementScore: new MetricValue<double>(64.8, true),
            AvgEngagementChangePercent: 3.2,
            BounceRatePercent: new MetricValue<double>(38.4, true),
            BounceRateChangePercent: -2.1,
            GoalConversions: new MetricValue<long>(goalConversions, true),
            GoalConversionsChangePercent: 6.7,
            ConversionRatePercent: new MetricValue<double>(conversionRate, true),
            ConversionRateChangePercent: -0.4
        );

        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<TrafficTrendPointDto>> GetEngagementTrendsAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var totalDays = Math.Clamp((int)(query.EndDateUtc.Date - query.StartDateUtc.Date).TotalDays + 1, 1, 365);
        var points = new List<TrafficTrendPointDto>();
        var step = totalDays > 60 ? 7 : 1;

        for (var i = 0; i < totalDays; i += step)
        {
            var date = query.StartDateUtc.Date.AddDays(i);
            var wave = Math.Sin(i * 0.45) * 260 + Math.Cos(i * 0.2) * 140;
            var weekendFactor = (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) ? 0.72 : 1.08;
            var visits = (long)Math.Max(180, Math.Round((1580 + wave) * weekendFactor * step));
            var pageViews = (long)Math.Round(visits * 3.24);
            var conversions = (long)Math.Round(visits * 0.048);
            var engagement = Math.Round(61.5 + Math.Sin(i * 0.3) * 6.5, 1);

            points.Add(new TrafficTrendPointDto(
                Date: date.ToString("yyyy-MM-dd"),
                Visits: visits,
                PageViews: pageViews,
                GoalConversions: conversions,
                AvgEngagement: engagement
            ));
        }

        return Task.FromResult<IReadOnlyList<TrafficTrendPointDto>>(points);
    }

    public Task<IReadOnlyList<PagePerformanceDto>> GetPagePerformanceAsync(DateRangeQuery query, int top = 20, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var pages = new List<PagePerformanceDto>
        {
            new("pg-home", "Home", "/", (long)(14200 * scale), (long)(28400 * scale), 92, 28.5, 78.4, (long)(680 * scale), 19.2),
            new("pg-solutions", "Enterprise Solutions", "/solutions/enterprise", (long)(8450 * scale), (long)(19200 * scale), 148, 24.1, 84.2, (long)(520 * scale), 15.8),
            new("pg-pricing", "Pricing & Plans", "/pricing", (long)(6920 * scale), (long)(14100 * scale), 115, 31.0, 74.6, (long)(490 * scale), 26.4),
            new("pg-demo", "Request a Demo", "/contact/request-demo", (long)(4120 * scale), (long)(6800 * scale), 165, 18.2, 89.1, (long)(440 * scale), 12.1),
            new("pg-blog-ai", "AI Personalization Guide", "/resources/ai-personalization-guide", (long)(5840 * scale), (long)(9100 * scale), 64, 58.7, 36.4, (long)(62 * scale), 54.3),
            new("pg-products-old", "Legacy Suite Overview", "/products/legacy-suite", (long)(3910 * scale), (long)(5200 * scale), 42, 66.2, 29.8, (long)(24 * scale), 61.5),
            new("pg-webinar", "Q4 Digital Summit Webinar", "/events/digital-summit", (long)(3240 * scale), (long)(5900 * scale), 128, 34.5, 71.0, (long)(210 * scale), 24.0),
            new("pg-case-study", "Global Retail Case Study", "/customers/global-retail", (long)(2890 * scale), (long)(6150 * scale), 174, 22.8, 82.5, (long)(185 * scale), 16.4),
            new("pg-docs", "Integration Documentation", "/developers/integration-docs", (long)(2650 * scale), (long)(7400 * scale), 52, 54.1, 39.2, (long)(18 * scale), 49.8),
            new("pg-careers", "Careers & Culture", "/about/careers", (long)(1940 * scale), (long)(3100 * scale), 48, 61.4, 34.1, (long)(12 * scale), 57.2)
        };

        return Task.FromResult<IReadOnlyList<PagePerformanceDto>>(pages.Take(top).ToList());
    }

    public Task<IReadOnlyList<CampaignPerformanceDto>> GetCampaignPerformanceAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var campaigns = new List<CampaignPerformanceDto>
        {
            new("cmp-q4-search", "Q4 Enterprise Search", "Paid Search", (long)(11200 * scale), 76.4, (long)(780 * scale), 6.96),
            new("cmp-linkedin-abm", "LinkedIn ABM Executives", "Paid Social", (long)(7450 * scale), 81.2, (long)(560 * scale), 7.52),
            new("cmp-newsletter", "Monthly Insights Newsletter", "Email", (long)(5800 * scale), 71.8, (long)(390 * scale), 6.72),
            new("cmp-retarget", "Display Retargeting Wave 2", "Display", (long)(6400 * scale), 41.5, (long)(145 * scale), 2.27),
            new("cmp-partner-webinar", "Partner Co-Marketing Webinar", "Referral", (long)(3200 * scale), 68.9, (long)(240 * scale), 7.50)
        };

        return Task.FromResult<IReadOnlyList<CampaignPerformanceDto>>(campaigns);
    }

    public Task<IReadOnlyList<GoalConversionDto>> GetGoalConversionsAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var goals = new List<GoalConversionDto>
        {
            new("goal-demo", "Demo Request Submitted", (long)(840 * scale), 1.73, 100),
            new("goal-whitepaper", "Whitepaper Downloaded", (long)(690 * scale), 1.43, 45),
            new("goal-newsletter", "Newsletter Signup", (long)(510 * scale), 1.05, 25),
            new("goal-pricing", "Pricing Calculator Completed", (long)(300 * scale), 0.62, 60)
        };

        return Task.FromResult<IReadOnlyList<GoalConversionDto>>(goals);
    }

    public Task<IReadOnlyList<TrafficSourceDto>> GetTrafficSourcesAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var sources = new List<TrafficSourceDto>
        {
            new("Organic Search", "organic", (long)(18600 * scale), 38.4, (long)(1020 * scale), 5.48),
            new("Paid Search", "cpc", (long)(11200 * scale), 23.1, (long)(780 * scale), 6.96),
            new("Direct", "none", (long)(8920 * scale), 18.4, (long)(310 * scale), 3.48),
            new("Paid Social", "social", (long)(5600 * scale), 11.6, (long)(160 * scale), 2.86),
            new("Referral", "referral", (long)(4100 * scale), 8.5, (long)(70 * scale), 1.71)
        };

        return Task.FromResult<IReadOnlyList<TrafficSourceDto>>(sources);
    }

    public Task<IReadOnlyList<DeviceDistributionDto>> GetDeviceDistributionAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var devices = new List<DeviceDistributionDto>
        {
            new("Desktop", (long)(31470 * scale), 65.0),
            new("Mobile", (long)(14040 * scale), 29.0),
            new("Tablet", (long)(2910 * scale), 6.0)
        };

        return Task.FromResult<IReadOnlyList<DeviceDistributionDto>>(devices);
    }

    public Task<IReadOnlyList<GeographicDistributionDto>> GetGeographicDistributionAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var geo = new List<GeographicDistributionDto>
        {
            new("United States", "US", (long)(21300 * scale), 44.0, (long)(1120 * scale)),
            new("United Kingdom", "GB", (long)(7750 * scale), 16.0, (long)(410 * scale)),
            new("Germany", "DE", (long)(5320 * scale), 11.0, (long)(270 * scale)),
            new("Canada", "CA", (long)(4360 * scale), 9.0, (long)(210 * scale)),
            new("Australia", "AU", (long)(3390 * scale), 7.0, (long)(150 * scale)),
            new("Other", "OTHER", (long)(6300 * scale), 13.0, (long)(180 * scale))
        };

        return Task.FromResult<IReadOnlyList<GeographicDistributionDto>>(geo);
    }

    public Task<IReadOnlyList<AudienceSegmentSummaryDto>> GetAudienceSummaryAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var scale = GetDurationScale(query);
        var segments = new List<AudienceSegmentSummaryDto>
        {
            new("seg-high-engaged", "Highly Engaged Visitors", "Engagement Score >= 75 and >= 3 Page Views", false, (long)(9840 * scale), 28.8, 84.6, 11.4),
            new("seg-first-time", "First-Time Visitors", "New xDB Contact with 1st Interaction", true, (long)(21190 * scale), 62.0, 52.3, 2.8),
            new("seg-returning", "Returning Visitors", "2+ Recorded Visits in Period", true, (long)(12990 * scale), 38.0, 74.1, 8.2),
            new("seg-campaign", "Campaign-Driven Visitors", "Arrived via Tracked Marketing Campaign", true, (long)(14800 * scale), 43.3, 68.5, 6.4),
            new("seg-abandoned", "Journey Abandoners", "Entered /pricing or /contact/request-demo without Goal Completion", false, (long)(4120 * scale), 12.1, 46.2, 0.0)
        };

        return Task.FromResult<IReadOnlyList<AudienceSegmentSummaryDto>>(segments);
    }

    public async Task<PeriodComparisonDto> CompareReportingPeriodsAsync(
        DateRangeQuery currentPeriod,
        DateRangeQuery previousPeriod,
        string currentLabel,
        string previousLabel,
        CancellationToken ct = default)
    {
        var current = await GetTrafficSummaryAsync(currentPeriod, ct);
        var prevScale = GetDurationScale(previousPeriod);

        // Deterministic baseline for previous period so period-over-period deltas are realistic
        var prevVisits = Math.Round(43_078 * prevScale);
        var prevUnique = Math.Round(31_130 * prevScale);
        var prevPageViews = Math.Round(137_510 * prevScale);
        var prevEngagement = 62.8;
        var prevBounce = 39.2;
        var prevConversions = Math.Round(2_193 * prevScale);
        var prevConvRate = prevVisits > 0 ? Math.Round(prevConversions / prevVisits * 100, 2) : 0;

        static PeriodComparisonItemDto BuildItem(string name, double? curr, double? prev)
        {
            if (!curr.HasValue || !prev.HasValue)
                return new PeriodComparisonItemDto(name, curr, prev, null, null, false);

            var abs = Math.Round(curr.Value - prev.Value, 2);
            var pct = prev.Value != 0 ? Math.Round((curr.Value - prev.Value) / prev.Value * 100, 2) : 0;
            return new PeriodComparisonItemDto(name, curr, prev, abs, pct, true);
        }

        var items = new List<PeriodComparisonItemDto>
        {
            BuildItem("Total Visits", current.TotalVisits.Value, prevVisits),
            BuildItem("Unique Visitors", current.UniqueVisitors.Value, prevUnique),
            BuildItem("Page Views", current.PageViews.Value, prevPageViews),
            BuildItem("Avg Engagement Score", current.AvgEngagementScore.Value, prevEngagement),
            BuildItem("Bounce Rate (%)", current.BounceRatePercent.Value, prevBounce),
            BuildItem("Goal Conversions", current.GoalConversions.Value, prevConversions),
            BuildItem("Conversion Rate (%)", current.ConversionRatePercent.Value, prevConvRate)
        };

        return new PeriodComparisonDto(currentLabel, previousLabel, items);
    }
}
