using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Persistence;

namespace SitecoreIntelligence.Infrastructure.Intelligence;

public class MarketingIntelligenceService : IMarketingIntelligenceService
{
    private readonly AppDbContext _dbContext;
    private readonly IAnalyticsProvider _analyticsProvider;
    private readonly ISitecoreContentProvider _contentProvider;
    private readonly ISitecoreXConnectProvider _xConnectProvider;
    private readonly IAICompletionService? _aiCompletion;
    private readonly IMemoryCache? _cache;
    private readonly ILogger<MarketingIntelligenceService>? _logger;

    public MarketingIntelligenceService(
        AppDbContext dbContext,
        IAnalyticsProvider analyticsProvider,
        ISitecoreContentProvider contentProvider,
        ISitecoreXConnectProvider xConnectProvider,
        IAICompletionService? aiCompletion = null,
        IMemoryCache? cache = null,
        ILogger<MarketingIntelligenceService>? logger = null)
    {
        _dbContext = dbContext;
        _analyticsProvider = analyticsProvider;
        _contentProvider = contentProvider;
        _xConnectProvider = xConnectProvider;
        _aiCompletion = aiCompletion;
        _cache = cache;
        _logger = logger;
    }

    public async Task<IReadOnlyList<MarketingInsightDto>> GenerateInsightsAsync(
        string? preset = "last_30_days",
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var (query, label) = DateRangeResolver.Resolve(preset, null, null, instanceId);
        var kpis = await _analyticsProvider.GetTrafficSummaryAsync(query, ct);
        var pages = await _analyticsProvider.GetPagePerformanceAsync(query, 20, ct);
        var sources = await _analyticsProvider.GetTrafficSourcesAsync(query, ct);
        var campaigns = await _analyticsProvider.GetCampaignPerformanceAsync(query, ct);
        var segments = await _analyticsProvider.GetAudienceSummaryAsync(query, ct);
        var journeys = await _xConnectProvider.GetVisitorJourneysAsync(query, ct);
        var contentItems = await _contentProvider.GetContentSummaryAsync(instanceId, ct);

        if (_aiCompletion is { IsConfigured: true })
        {
            var cacheKey = $"ai_insights:{instanceId?.ToString() ?? "default"}:{preset ?? "last_30_days"}";
            if (_cache is not null && _cache.TryGetValue(cacheKey, out IReadOnlyList<MarketingInsightDto>? cached) && cached is { Count: > 0 })
            {
                return cached;
            }

            var aiInsights = await TryGenerateAiInsightsAsync(
                label, kpis, pages, sources, campaigns, segments, journeys, contentItems, ct);
            if (aiInsights.Count > 0)
            {
                _cache?.Set(cacheKey, (IReadOnlyList<MarketingInsightDto>)aiInsights, TimeSpan.FromMinutes(10));
                return aiInsights;
            }
        }

        var insights = new List<MarketingInsightDto>();
        var now = DateTime.UtcNow;

        var totalVisits = kpis.TotalVisits.Value ?? 0;
        var minSignificantVisits = Math.Max(5, (long)(totalVisits * 0.03));

        if (kpis.VisitsChangePercent.HasValue && kpis.ConversionRateChangePercent.HasValue &&
            kpis.VisitsChangePercent.Value > 5 && kpis.ConversionRateChangePercent.Value < 0)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                "Traffic increased while conversion rate softened",
                $"Total visits grew by {kpis.VisitsChangePercent.Value:F1}%, but overall conversion rate changed by {kpis.ConversionRateChangePercent.Value:F1}%.",
                $"Visits: {kpis.TotalVisits.Value:N0}, Goal Conversions: {kpis.GoalConversions.Value:N0}, Conversion Rate: {kpis.ConversionRatePercent.Value:F2}%",
                label,
                "Previous period",
                "Incremental acquisition traffic is not converting at the same efficiency as existing traffic.",
                "Audit landing page relevance and CTA visibility for newly acquired paid/organic traffic.",
                InsightPriority.High,
                0.88,
                _analyticsProvider.IsMockData,
                now
            ));
        }
        else if (kpis.VisitsChangePercent.HasValue && kpis.VisitsChangePercent.Value < -10)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                "Website traffic declined compared to the previous period",
                $"Total visits decreased by {Math.Abs(kpis.VisitsChangePercent.Value):F1}% ({totalVisits:N0} visits in {label}).",
                $"Visits: {totalVisits:N0} ({kpis.VisitsChangePercent.Value:F1}%), Page Views: {kpis.PageViews.Value:N0}, Conversions: {kpis.GoalConversions.Value:N0}",
                label,
                "Previous period",
                "Lower acquisition volume reduces top-of-funnel goal completions.",
                "Review recent campaign activity, email sends, and top entry pages to recover visit volume.",
                InsightPriority.High,
                0.86,
                _analyticsProvider.IsMockData,
                now
            ));
        }

        var lowEngPage = pages.Where(p => p.Visits >= minSignificantVisits && p.EngagementScore < 45).OrderByDescending(p => p.Visits).FirstOrDefault();
        if (lowEngPage is not null)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                $"High-traffic page '{lowEngPage.PageName}' has low engagement",
                $"{lowEngPage.Url} attracted {lowEngPage.Visits:N0} visits but achieved an engagement score of only {lowEngPage.EngagementScore:F1} with a {lowEngPage.BounceRatePercent:F1}% bounce rate.",
                $"Visits: {lowEngPage.Visits:N0}, Engagement: {lowEngPage.EngagementScore:F1}, Exit Rate: {lowEngPage.ExitRatePercent:F1}%",
                label,
                "Site Average",
                "High visitor volume is leaving without interacting with key conversion paths.",
                "Add clear next-step CTAs, internal links to solution/pricing pages, and refresh above-the-fold copy.",
                InsightPriority.Critical,
                0.92,
                _analyticsProvider.IsMockData,
                now
            ));
        }

        var activeSources = sources.Where(s => s.Visits >= minSignificantVisits).ToList();
        if (activeSources.Count >= 2)
        {
            var topChannel = activeSources.OrderByDescending(s => s.ConversionRatePercent).First();
            var bottomChannel = activeSources.OrderBy(s => s.ConversionRatePercent).First();
            if (topChannel.Source != bottomChannel.Source && topChannel.ConversionRatePercent > bottomChannel.ConversionRatePercent)
            {
                insights.Add(new MarketingInsightDto(
                    Guid.NewGuid(),
                    $"{topChannel.Source} converts significantly better than {bottomChannel.Source}",
                    $"{topChannel.Source} converts at {topChannel.ConversionRatePercent:F2}% compared to {bottomChannel.Source} at {bottomChannel.ConversionRatePercent:F2}%.",
                    $"{topChannel.Source}: {topChannel.Visits:N0} visits ({topChannel.GoalConversions:N0} conversions) vs {bottomChannel.Source}: {bottomChannel.Visits:N0} visits ({bottomChannel.GoalConversions:N0} conversions)",
                    label,
                    "Channel Benchmark",
                    "Focusing effort on higher-converting acquisition channels yields more goal completions per visit.",
                    $"Scale {topChannel.Source} campaigns and optimize landing experiences for {bottomChannel.Source} visitors.",
                    InsightPriority.Medium,
                    0.85,
                    _analyticsProvider.IsMockData,
                    now
                ));
            }
        }

        var weakCampaign = campaigns.Where(c => c.Visits >= minSignificantVisits).OrderBy(c => c.ConversionRatePercent).FirstOrDefault();
        if (weakCampaign is not null)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                $"Campaign '{weakCampaign.CampaignName}' drives traffic with low goal completion",
                $"{weakCampaign.CampaignName} ({weakCampaign.Channel}) generated {weakCampaign.Visits:N0} visits but only {weakCampaign.ConversionRatePercent:F2}% conversion rate.",
                $"Visits: {weakCampaign.Visits:N0}, Engagement: {weakCampaign.EngagementScore:F1}, Conversions: {weakCampaign.GoalConversions:N0}",
                label,
                "Campaign Portfolio",
                "Ad spend efficiency is reduced by low post-click conversion.",
                "Align campaign ad copy with dedicated conversion-focused landing pages or reallocate budget.",
                InsightPriority.High,
                0.84,
                _analyticsProvider.IsMockData,
                now
            ));
        }

        var dropOffJourney = journeys.OrderBy(j => j.CompletionRatePercent).FirstOrDefault();
        if (dropOffJourney is not null)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                $"Journey drop-off detected from '{dropOffJourney.EntryPage}'",
                $"{dropOffJourney.VisitorCount:N0} visitors entered at {dropOffJourney.EntryPage} with only {dropOffJourney.CompletionRatePercent:F1}% goal completion.",
                $"Path: {string.Join(" -> ", dropOffJourney.PageSequence)}",
                label,
                "Journey Benchmark",
                "Visitors are exiting mid-journey before reaching demo or lead-capture goals.",
                "Introduce contextual conversion prompts and guided navigation along this visitor path.",
                InsightPriority.High,
                0.81,
                _xConnectProvider.IsMockData,
                now
            ));
        }

        return insights;
    }

    public async Task<IReadOnlyList<MarketingOpportunityDto>> GetOrGenerateOpportunitiesAsync(
        string? preset = "last_30_days",
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var targetInstanceId = instanceId ?? await _dbContext.SitecoreInstances
            .Where(i => i.IsDefault)
            .Select(i => i.Id)
            .FirstOrDefaultAsync(ct);

        var existing = await _dbContext.MarketingOpportunities
            .AsNoTracking()
            .Where(o => o.SitecoreInstanceId == targetInstanceId)
            .OrderByDescending(o => o.Priority)
            .ThenByDescending(o => o.CreatedAtUtc)
            .ToListAsync(ct);

        if (existing.Count == 0)
        {
            var opportunities = await GenerateOpportunitiesAsync(preset, targetInstanceId, ct);
            foreach (var ins in opportunities)
            {
                _dbContext.MarketingOpportunities.Add(new MarketingOpportunity
                {
                    SitecoreInstanceId = targetInstanceId,
                    ProblemIdentified = ins.Title,
                    SupportingAnalyticsJson = ins.SupportingAnalytics,
                    PotentialBusinessImpact = ins.BusinessImpact,
                    RecommendedAction = ins.RecommendedAction,
                    Priority = ins.Priority,
                    Confidence = ins.Confidence,
                    Status = OpportunityStatus.New,
                    IsMockData = ins.IsMockData
                });
            }
            await _dbContext.SaveChangesAsync(ct);

            existing = await _dbContext.MarketingOpportunities
                .AsNoTracking()
                .Where(o => o.SitecoreInstanceId == targetInstanceId)
                .OrderByDescending(o => o.Priority)
                .ThenByDescending(o => o.CreatedAtUtc)
                .ToListAsync(ct);
        }

        return existing.Select(o => new MarketingOpportunityDto(
            o.Id,
            o.ProblemIdentified,
            o.SupportingAnalyticsJson,
            o.PotentialBusinessImpact,
            o.RecommendedAction,
            o.Priority,
            o.Confidence,
            o.Status,
            o.IsMockData,
            o.CreatedAtUtc,
            o.UpdatedAtUtc
        )).ToList();
    }

    public async Task<IReadOnlyList<MarketingOpportunityDto>> RefreshOpportunitiesAsync(
        string? preset = "last_30_days",
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var targetInstanceId = instanceId ?? await _dbContext.SitecoreInstances
            .Where(i => i.IsDefault)
            .Select(i => i.Id)
            .FirstOrDefaultAsync(ct);

        var staleNew = await _dbContext.MarketingOpportunities
            .Where(o => o.SitecoreInstanceId == targetInstanceId && o.Status == OpportunityStatus.New)
            .ToListAsync(ct);

        if (staleNew.Count > 0)
        {
            _dbContext.MarketingOpportunities.RemoveRange(staleNew);
            await _dbContext.SaveChangesAsync(ct);
        }

        return await GetOrGenerateOpportunitiesAsync(preset, targetInstanceId, ct);
    }

    public async Task<MarketingOpportunityDto?> UpdateOpportunityStatusAsync(
        Guid opportunityId,
        OpportunityStatus status,
        CancellationToken ct = default)
    {
        var opp = await _dbContext.MarketingOpportunities.FirstOrDefaultAsync(o => o.Id == opportunityId, ct);
        if (opp is null) return null;

        opp.Status = status;
        opp.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(ct);

        return new MarketingOpportunityDto(
            opp.Id,
            opp.ProblemIdentified,
            opp.SupportingAnalyticsJson,
            opp.PotentialBusinessImpact,
            opp.RecommendedAction,
            opp.Priority,
            opp.Confidence,
            opp.Status,
            opp.IsMockData,
            opp.CreatedAtUtc,
            opp.UpdatedAtUtc
        );
    }

    public async Task<ContentIntelligenceDto> GetContentIntelligenceAsync(
        string? preset = "last_30_days",
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        var (query, _) = DateRangeResolver.Resolve(preset, null, null, instanceId);
        var pages = await _analyticsProvider.GetPagePerformanceAsync(query, 20, ct);
        var items = await _contentProvider.GetContentSummaryAsync(instanceId, ct);

        return new ContentIntelligenceDto(
            IsMockData: _analyticsProvider.IsMockData || _contentProvider.IsMockData,
            Pages: pages,
            ContentItems: items
        );
    }

    private async Task<List<MarketingInsightDto>> TryGenerateAiInsightsAsync(
        string periodLabel,
        KpiComparisonDto kpis,
        IReadOnlyList<PagePerformanceDto> pages,
        IReadOnlyList<TrafficSourceDto> sources,
        IReadOnlyList<CampaignPerformanceDto> campaigns,
        IReadOnlyList<AudienceSegmentSummaryDto> segments,
        IReadOnlyList<VisitorJourneySummaryDto> journeys,
        IReadOnlyList<ContentItemSummaryDto> contentItems,
        CancellationToken ct)
    {
        try
        {
            var payload = new
            {
                period = periodLabel,
                kpis = new
                {
                    visits = kpis.TotalVisits.Value,
                    visitsChangePct = kpis.VisitsChangePercent,
                    uniqueVisitors = kpis.UniqueVisitors.Value,
                    pageViews = kpis.PageViews.Value,
                    bounceRatePct = kpis.BounceRatePercent.Value,
                    goalConversions = kpis.GoalConversions.Value,
                    conversionRatePct = kpis.ConversionRatePercent.Value,
                    conversionRateChangePct = kpis.ConversionRateChangePercent
                },
                topPages = pages.Take(5).Select(p => new { p.PageName, p.Url, p.Visits, p.BounceRatePercent, p.EngagementScore, p.GoalConversions }),
                channels = sources.Take(5).Select(s => new { s.Source, s.Visits, s.GoalConversions, s.ConversionRatePercent }),
                campaigns = campaigns.Take(5).Select(c => new { c.CampaignName, c.Visits, c.GoalConversions, c.ConversionRatePercent }),
                segments = segments.Take(4).Select(s => new { s.SegmentName, s.VisitorCount, s.ConversionRatePercent }),
                journeys = journeys.Take(4).Select(j => new { j.EntryPage, j.ExitPage, j.VisitorCount, j.CompletionRatePercent }),
                contentGaps = new
                {
                    missingSeoCount = contentItems.Count(c => !c.HasSeoMetadata),
                    unpublishedChangesCount = contentItems.Count(c => c.HasUnpublishedChanges)
                }
            };

            const string systemPrompt = """
                You are a Sitecore Digital Marketing Strategist.
                Analyze the JSON metrics and return 3 to 4 concise, data-backed marketing insights and improvement actions.
                Cite ONLY exact numbers/URLs/names from the JSON.
                Return valid JSON:
                {"insights":[{"title":"...","explanation":"...","supportingAnalytics":"...","comparisonContext":"...","businessImpact":"...","recommendedAction":"...","priority":"Critical|High|Medium|Low","confidence":0.85}]}
                """;

            var raw = await _aiCompletion!.CompleteAsync(systemPrompt, JsonSerializer.Serialize(payload), expectJson: true, ct);
            if (string.IsNullOrWhiteSpace(raw)) return new List<MarketingInsightDto>();

            using var doc = JsonDocument.Parse(raw);
            if (!doc.RootElement.TryGetProperty("insights", out var arr) || arr.ValueKind != JsonValueKind.Array)
            {
                return new List<MarketingInsightDto>();
            }

            var now = DateTime.UtcNow;
            var list = new List<MarketingInsightDto>();
            foreach (var el in arr.EnumerateArray())
            {
                var title = el.TryGetProperty("title", out var t) ? t.GetString() : null;
                var explanation = el.TryGetProperty("explanation", out var ex) ? ex.GetString() : null;
                var evidence = el.TryGetProperty("supportingAnalytics", out var ev) ? ev.GetString() : null;
                var cmp = el.TryGetProperty("comparisonContext", out var cm) ? cm.GetString() : "Site Benchmark";
                var impact = el.TryGetProperty("businessImpact", out var imp) ? imp.GetString() : null;
                var action = el.TryGetProperty("recommendedAction", out var act) ? act.GetString() : null;
                var prioStr = el.TryGetProperty("priority", out var pr) ? pr.GetString() : "Medium";
                var conf = el.TryGetProperty("confidence", out var cf) && cf.TryGetDouble(out var d) ? Math.Clamp(d, 0.5, 0.99) : 0.85;

                if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(action)) continue;

                var priority = Enum.TryParse<InsightPriority>(prioStr, ignoreCase: true, out var parsed)
                    ? parsed
                    : InsightPriority.Medium;

                list.Add(new MarketingInsightDto(
                    Guid.NewGuid(),
                    title,
                    explanation ?? title,
                    evidence ?? string.Empty,
                    periodLabel,
                    cmp ?? "Site Benchmark",
                    impact ?? string.Empty,
                    action,
                    priority,
                    conf,
                    _analyticsProvider.IsMockData,
                    now
                ));
            }

            return list;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "AI insight generation failed; falling back to deterministic rules.");
            return new List<MarketingInsightDto>();
        }
    }

    private async Task<IReadOnlyList<MarketingInsightDto>> GenerateOpportunitiesAsync(
        string? preset,
        Guid instanceId,
        CancellationToken ct)
    {
        var (query, label) = DateRangeResolver.Resolve(preset, null, null, instanceId);
        var kpis = await _analyticsProvider.GetTrafficSummaryAsync(query, ct);
        var pages = await _analyticsProvider.GetPagePerformanceAsync(query, 10, ct);
        var sources = await _analyticsProvider.GetTrafficSourcesAsync(query, ct);
        var campaigns = await _analyticsProvider.GetCampaignPerformanceAsync(query, ct);
        var journeys = await _xConnectProvider.GetVisitorJourneysAsync(query, ct);
        var contentItems = await _contentProvider.GetContentSummaryAsync(instanceId, ct);

        if (_aiCompletion is { IsConfigured: true })
        {
            try
            {
                var payload = new
                {
                    period = label,
                    totalVisits = kpis.TotalVisits.Value,
                    conversionRatePct = kpis.ConversionRatePercent.Value,
                    highBouncePages = pages.OrderByDescending(p => p.BounceRatePercent).Take(5).Select(p => new { p.PageName, p.Url, p.Visits, p.BounceRatePercent, p.GoalConversions }),
                    channels = sources.Take(5).Select(s => new { s.Source, s.Visits, s.GoalConversions, s.ConversionRatePercent }),
                    lowConvertingCampaigns = campaigns.OrderBy(c => c.ConversionRatePercent).Take(4).Select(c => new { c.CampaignName, c.Visits, c.GoalConversions, c.ConversionRatePercent }),
                    dropOffJourneys = journeys.OrderBy(j => j.CompletionRatePercent).Take(4).Select(j => new { j.EntryPage, j.ExitPage, j.VisitorCount, j.CompletionRatePercent }),
                    missingSeoPages = contentItems.Where(c => !c.HasSeoMetadata).Take(5).Select(c => c.Path),
                    unpublishedPages = contentItems.Where(c => c.HasUnpublishedChanges).Take(5).Select(c => c.Path)
                };

                const string systemPrompt = """
                    You are a Sitecore Conversion Rate Optimization (CRO) Lead.
                    Generate EXACTLY 4 distinct, executable optimization tasks for the marketing & content team—one for each category if data exists:
                    1) Landing Page / UX & CTA Optimization
                    2) SEO & Content Publishing Fix
                    3) Campaign / Channel Budget Reallocation
                    4) Visitor Journey Drop-Off Fix
                    Cite ONLY exact URLs, numbers, and names from the JSON.
                    Return valid JSON with 4 items in "insights":
                    {"insights":[{"title":"Actionable task title","explanation":"...","supportingAnalytics":"Exact numbers/URLs","comparisonContext":"CRO Target","businessImpact":"Expected conversion/traffic impact","recommendedAction":"Concrete step-by-step fix","priority":"Critical|High|Medium|Low","confidence":0.85}]}
                    """;

                var raw = await _aiCompletion.CompleteAsync(systemPrompt, JsonSerializer.Serialize(payload), expectJson: true, ct);
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    using var doc = JsonDocument.Parse(raw);
                    if (doc.RootElement.TryGetProperty("insights", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    {
                        var now = DateTime.UtcNow;
                        var parsedList = new List<MarketingInsightDto>();
                        foreach (var el in arr.EnumerateArray())
                        {
                            var title = el.TryGetProperty("title", out var t) ? t.GetString() : null;
                            var evidence = el.TryGetProperty("supportingAnalytics", out var ev) ? ev.GetString() : null;
                            var impact = el.TryGetProperty("businessImpact", out var imp) ? imp.GetString() : null;
                            var action = el.TryGetProperty("recommendedAction", out var act) ? act.GetString() : null;
                            var prioStr = el.TryGetProperty("priority", out var pr) ? pr.GetString() : "Medium";
                            var conf = el.TryGetProperty("confidence", out var cf) && cf.TryGetDouble(out var d) ? Math.Clamp(d, 0.5, 0.99) : 0.85;
                            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(action)) continue;
                            var priority = Enum.TryParse<InsightPriority>(prioStr, ignoreCase: true, out var p) ? p : InsightPriority.Medium;
                            parsedList.Add(new MarketingInsightDto(Guid.NewGuid(), title, title, evidence ?? "", label, "CRO Target", impact ?? "", action, priority, conf, _analyticsProvider.IsMockData, now));
                        }
                        if (parsedList.Count >= 2)
                        {
                            return parsedList;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Dedicated AI opportunity generation failed; falling back.");
            }
        }

        return await GenerateInsightsAsync(preset, instanceId, ct);
    }
}
