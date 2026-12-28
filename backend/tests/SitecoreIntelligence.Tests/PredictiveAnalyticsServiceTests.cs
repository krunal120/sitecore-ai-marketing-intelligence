using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SitecoreIntelligence.Infrastructure.AI;
using SitecoreIntelligence.Infrastructure.Providers.Mock;

namespace SitecoreIntelligence.Tests;

public class PredictiveAnalyticsServiceTests
{
    [Fact]
    public async Task ForecastTrafficAsync_WithMockData_ReturnsForecastAndModelMetadata()
    {
        var config = new Mock<IConfiguration>();
        var service = new PredictiveAnalyticsService(
            new MockAnalyticsProvider(),
            config.Object,
            NullLogger<PredictiveAnalyticsService>.Instance
        );

        var result = await service.ForecastTrafficAsync(14);

        Assert.True(result.IsMockData);
        Assert.Equal(14, result.Forecast.Count);
        Assert.False(string.IsNullOrWhiteSpace(result.ModelVersion));
        Assert.False(string.IsNullOrWhiteSpace(result.TrainingPeriod));
        Assert.NotEmpty(result.Limitations);
    }
}
