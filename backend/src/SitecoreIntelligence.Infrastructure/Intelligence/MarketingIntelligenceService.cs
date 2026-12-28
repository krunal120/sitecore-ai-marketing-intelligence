using Microsoft.EntityFrameworkCore;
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

    public MarketingIntelligenceService(
        AppDbContext dbContext,
        IAnalyticsProvider analyticsProvider,
        ISitecoreContentProvider contentProvider,
        ISitecoreXConnectProvider xConnectProvider)
    {
        _dbContext = dbContext;
        _analyticsProvider = analyticsProvider;
        _contentProvider = contentProvider;
        _xConnectProvider = xConnectProvider;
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
        var journeys = await _xConnectProvider.GetVisitorJourneysAsync(query, ct);

        var insights = new List<MarketingInsightDto>();
        var now = DateTime.UtcNow;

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

        var lowEngPage = pages.Where(p => p.Visits >= 1000 && p.EngagementScore < 45).OrderByDescending(p => p.Visits).FirstOrDefault();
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

        var organic = sources.FirstOrDefault(s => s.Source.Contains("Organic", StringComparison.OrdinalIgnoreCase));
        var referral = sources.FirstOrDefault(s => s.Source.Contains("Referral", StringComparison.OrdinalIgnoreCase));
        if (organic is not null && referral is not null && organic.ConversionRatePercent > referral.ConversionRatePercent)
        {
            insights.Add(new MarketingInsightDto(
                Guid.NewGuid(),
                "Organic Search converts significantly better than Referral traffic",
                $"Organic Search converts at {organic.ConversionRatePercent:F2}% compared to Referral traffic at {referral.ConversionRatePercent:F2}%.",
                $"Organic: {organic.Visits:N0} visits ({organic.GoalConversions:N0} conversions) vs Referral: {referral.Visits:N0} visits ({referral.GoalConversions:N0} conversions)",
                label,
                "Channel Benchmark",
                "Focusing SEO and organic content investments yields higher-intent leads.",
                "Expand high-intent organic landing pages and review low-converting referral partners.",
                InsightPriority.Medium,
                0.85,
                _analyticsProvider.IsMockData,
                now
            ));
        }

        var weakCampaign = campaigns.Where(c => c.Visits >= 1000).OrderBy(c => c.ConversionRatePercent).FirstOrDefault();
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
            var insights = await GenerateInsightsAsync(preset, targetInstanceId, ct);
            foreach (var ins in insights)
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
}
