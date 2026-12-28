using Microsoft.EntityFrameworkCore;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Intelligence;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Providers.Mock;

namespace SitecoreIntelligence.Tests;

public class MarketingIntelligenceServiceTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static MarketingIntelligenceService CreateService(AppDbContext db) =>
        new(
            db,
            new MockAnalyticsProvider(),
            new MockSitecoreContentProvider(),
            new MockSitecoreXConnectProvider()
        );

    [Fact]
    public async Task GenerateInsightsAsync_ProducesEvidenceBasedInsights()
    {
        await using var db = CreateDb();
        var service = CreateService(db);

        var insights = await service.GenerateInsightsAsync("last_30_days");

        Assert.NotEmpty(insights);
        Assert.All(insights, i =>
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Title));
            Assert.False(string.IsNullOrWhiteSpace(i.SupportingAnalytics));
            Assert.False(string.IsNullOrWhiteSpace(i.RecommendedAction));
            Assert.True(i.IsMockData);
        });
    }

    [Fact]
    public async Task Opportunities_GetOrGenerateAndUpdateStatus_PersistsInDatabase()
    {
        await using var db = CreateDb();
        var instance = new SitecoreInstance { Name = "Test Instance", IsDefault = true };
        db.SitecoreInstances.Add(instance);
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var opportunities = await service.GetOrGenerateOpportunitiesAsync("last_30_days", instance.Id);

        Assert.NotEmpty(opportunities);
        var first = opportunities[0];
        Assert.Equal(OpportunityStatus.New, first.Status);

        var updated = await service.UpdateOpportunityStatusAsync(first.Id, OpportunityStatus.InProgress);
        Assert.NotNull(updated);
        Assert.Equal(OpportunityStatus.InProgress, updated!.Status);
    }

    [Fact]
    public async Task GetContentIntelligenceAsync_ReturnsPagesAndContentItems()
    {
        await using var db = CreateDb();
        var service = CreateService(db);

        var content = await service.GetContentIntelligenceAsync("last_30_days");

        Assert.True(content.IsMockData);
        Assert.NotEmpty(content.Pages);
        Assert.NotEmpty(content.ContentItems);
    }
}
