using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Infrastructure.AI;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Providers.Mock;

namespace SitecoreIntelligence.Tests;

public class AIAssistantServiceTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static AIAssistantService CreateService(AppDbContext db)
    {
        var registry = new AnalyticsToolRegistry(
            new MockAnalyticsProvider(),
            new MockSitecoreContentProvider(),
            new MockSitecoreXConnectProvider()
        );
        var httpFactory = new Mock<IHttpClientFactory>();
        var config = new Mock<IConfiguration>();
        config.Setup(c => c["OpenAI:ApiKey"]).Returns(string.Empty);

        return new AIAssistantService(
            db,
            registry,
            httpFactory.Object,
            config.Object,
            NullLogger<AIAssistantService>.Instance
        );
    }

    [Fact]
    public async Task AskAsync_UnderperformingPagesQuestion_PersistsConversationAndReturnsStructuredResponse()
    {
        await using var db = CreateDb();
        var service = CreateService(db);
        var userId = Guid.NewGuid();

        var res = await service.AskAsync(userId, new AskAssistantRequest(
            "Which pages have high traffic but low engagement during the last 30 days?"
        ));

        Assert.NotEqual(Guid.Empty, res.ConversationId);
        Assert.True(res.Response.IsMockData);
        Assert.NotEmpty(res.Response.Insights);
        Assert.NotEmpty(res.Response.Recommendations);
        Assert.NotNull(res.Response.Visualization);
        Assert.NotEmpty(res.Response.Visualization!.Data);

        var detail = await service.GetConversationAsync(userId, res.ConversationId);
        Assert.NotNull(detail);
        Assert.Equal(2, detail!.Messages.Count);
    }

    [Fact]
    public async Task AskAsync_FollowUpAndDelete_RespectsUserIsolation()
    {
        await using var db = CreateDb();
        var service = CreateService(db);
        var userA = Guid.NewGuid();
        var userB = Guid.NewGuid();

        var first = await service.AskAsync(userA, new AskAssistantRequest("Which campaigns generated the most conversions?"));
        var second = await service.AskAsync(userA, new AskAssistantRequest("Compare last 30 days with previous period", first.ConversationId));

        Assert.Equal(first.ConversationId, second.ConversationId);

        var detail = await service.GetConversationAsync(userA, first.ConversationId);
        Assert.Equal(4, detail!.Messages.Count);

        // User B cannot access or delete User A's conversation
        Assert.Null(await service.GetConversationAsync(userB, first.ConversationId));
        Assert.False(await service.DeleteConversationAsync(userB, first.ConversationId));
        Assert.True(await service.DeleteConversationAsync(userA, first.ConversationId));
    }
}
