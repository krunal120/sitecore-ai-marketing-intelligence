using SitecoreIntelligence.Application.DTOs;

namespace SitecoreIntelligence.Application.Interfaces;

public interface IPredictiveAnalyticsService
{
    Task<PredictiveForecastDto> ForecastTrafficAsync(int horizonDays = 14, Guid? instanceId = null, CancellationToken ct = default);
}
