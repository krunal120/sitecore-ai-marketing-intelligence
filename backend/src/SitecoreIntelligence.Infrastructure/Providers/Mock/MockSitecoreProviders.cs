using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Mock;

public class MockSitecoreContentProvider : ISitecoreContentProvider
{
    public string ProviderName => "MockSitecoreContentProvider";
    public bool IsMockData => true;

    public Task<IReadOnlyList<ContentItemSummaryDto>> GetContentSummaryAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        IReadOnlyList<ContentItemSummaryDto> items =
        [
            new("{110D559F-DEA5-42EA-9C1C-8A5DF7E70EF9}", "Home", "/sitecore/content/Corporate/Home", "LandingPage", true, false, true),
            new("{4B2C9A10-1234-4567-89AB-000000000002}", "Enterprise Solutions", "/sitecore/content/Corporate/Home/Solutions/Enterprise", "SolutionPage", true, false, true),
            new("{4B2C9A10-1234-4567-89AB-000000000003}", "Pricing & Plans", "/sitecore/content/Corporate/Home/Pricing", "PricingPage", true, true, true),
            new("{4B2C9A10-1234-4567-89AB-000000000004}", "AI Personalization Guide", "/sitecore/content/Corporate/Home/Resources/AI-Personalization", "ArticlePage", true, false, false),
            new("{4B2C9A10-1234-4567-89AB-000000000005}", "Q1 Campaign Draft", "/sitecore/content/Corporate/Home/Campaigns/Q1-Launch", "CampaignPage", false, true, false)
        ];
        return Task.FromResult(items);
    }
}

public class MockSitecoreXConnectProvider : ISitecoreXConnectProvider
{
    public string ProviderName => "MockSitecoreXConnectProvider";
    public bool IsMockData => true;

    public Task<IReadOnlyList<VisitorJourneySummaryDto>> GetVisitorJourneysAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        IReadOnlyList<VisitorJourneySummaryDto> journeys =
        [
            new("jrn-1", "/", "/contact/request-demo", ["/", "/solutions/enterprise", "/pricing", "/contact/request-demo"], 1840, 23.9),
            new("jrn-2", "/resources/ai-personalization-guide", "/resources/ai-personalization-guide", ["/resources/ai-personalization-guide", "/solutions/enterprise"], 2410, 4.2),
            new("jrn-3", "/events/digital-summit", "/pricing", ["/events/digital-summit", "/pricing"], 1120, 18.7)
        ];
        return Task.FromResult(journeys);
    }

    public Task<long?> GetUniqueVisitorsCountAsync(DateRangeQuery query, CancellationToken ct = default)
        => Task.FromResult<long?>(34_180);
}

public class MockSitecoreReferenceDataProvider : ISitecoreReferenceDataProvider
{
    public string ProviderName => "MockSitecoreReferenceDataProvider";
    public bool IsMockData => true;

    public Task<IReadOnlyList<MarketingDefinitionDto>> GetCampaignDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        IReadOnlyList<MarketingDefinitionDto> defs =
        [
            new("cmp-q4-search", "Q4 Enterprise Search", "Paid Search", true),
            new("cmp-linkedin-abm", "LinkedIn ABM Executives", "Paid Social", true),
            new("cmp-newsletter", "Monthly Insights Newsletter", "Email", true)
        ];
        return Task.FromResult(defs);
    }

    public Task<IReadOnlyList<MarketingDefinitionDto>> GetGoalDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        IReadOnlyList<MarketingDefinitionDto> defs =
        [
            new("goal-demo", "Demo Request Submitted", "Lead Generation", true),
            new("goal-whitepaper", "Whitepaper Downloaded", "Content Engagement", true),
            new("goal-newsletter", "Newsletter Signup", "Subscription", true)
        ];
        return Task.FromResult(defs);
    }
}
