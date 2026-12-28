using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Infrastructure.Providers.Mock;
using SitecoreIntelligence.Infrastructure.Providers.Sitecore;

namespace SitecoreIntelligence.Tests;

public class AnalyticsServiceTests
{
    [Fact]
    public async Task GetDashboardOverviewAsync_WithMockProvider_ReturnsLabeledMockData()
    {
        var provider = new MockAnalyticsProvider();
        var service = new AnalyticsService(provider);

        var overview = await service.GetDashboardOverviewAsync("last_30_days", null, null);

        Assert.True(overview.IsMockData);
        Assert.Contains("Mock", overview.ProviderName);
        Assert.Equal("Last 30 days", overview.ReportingPeriodLabel);
        Assert.True(overview.Kpis.TotalVisits.IsAvailable);
        Assert.True(overview.Kpis.TotalVisits.Value > 0);
        Assert.NotEmpty(overview.TrafficTrends);
        Assert.NotEmpty(overview.TopPages);
        Assert.NotEmpty(overview.UnderperformingPages);
        Assert.NotEmpty(overview.TopCampaigns);
    }

    [Fact]
    public async Task GetDashboardOverviewAsync_WithSitecoreStubProvider_MarksMetricsUnavailable()
    {
        var config = new Mock<IConfiguration>();
        var xConnect = new SitecoreXConnectProvider(config.Object, NullLogger<SitecoreXConnectProvider>.Instance);
        var provider = new SitecoreReportingProvider(config.Object, xConnect, NullLogger<SitecoreReportingProvider>.Instance);
        var service = new AnalyticsService(provider);

        var overview = await service.GetDashboardOverviewAsync("last_7_days", null, null);

        Assert.False(overview.IsMockData);
        Assert.False(overview.Kpis.TotalVisits.IsAvailable);
        Assert.Null(overview.Kpis.TotalVisits.Value);
        Assert.NotNull(overview.Kpis.TotalVisits.UnavailableReason);
    }

    [Fact]
    public async Task GetDashboardOverviewAsync_WithInvalidCustomRange_ThrowsArgumentException()
    {
        var provider = new MockAnalyticsProvider();
        var service = new AnalyticsService(provider);

        var start = new DateTime(2026, 12, 20, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetDashboardOverviewAsync("custom", start, end));
    }
}
