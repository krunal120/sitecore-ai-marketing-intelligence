using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

public class SitecoreReferenceDataProvider : ISitecoreReferenceDataProvider
{
    public string ProviderName => "SitecoreReferenceDataProvider (Read-Only RefData)";
    public bool IsMockData => false;

    public Task<IReadOnlyList<MarketingDefinitionDto>> GetCampaignDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<MarketingDefinitionDto>>(Array.Empty<MarketingDefinitionDto>());

    public Task<IReadOnlyList<MarketingDefinitionDto>> GetGoalDefinitionsAsync(Guid? instanceId = null, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<MarketingDefinitionDto>>(Array.Empty<MarketingDefinitionDto>());
}
