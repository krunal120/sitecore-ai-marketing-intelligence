using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Domain.Enums;

namespace SitecoreIntelligence.Application.Interfaces;

public interface IMarketingIntelligenceService
{
    Task<IReadOnlyList<MarketingInsightDto>> GenerateInsightsAsync(string? preset = "last_30_days", Guid? instanceId = null, CancellationToken ct = default);
    Task<IReadOnlyList<MarketingOpportunityDto>> GetOrGenerateOpportunitiesAsync(string? preset = "last_30_days", Guid? instanceId = null, CancellationToken ct = default);
    Task<IReadOnlyList<MarketingOpportunityDto>> RefreshOpportunitiesAsync(string? preset = "last_30_days", Guid? instanceId = null, CancellationToken ct = default);
    Task<MarketingOpportunityDto?> UpdateOpportunityStatusAsync(Guid opportunityId, OpportunityStatus status, CancellationToken ct = default);
    Task<ContentIntelligenceDto> GetContentIntelligenceAsync(string? preset = "last_30_days", Guid? instanceId = null, CancellationToken ct = default);
}
