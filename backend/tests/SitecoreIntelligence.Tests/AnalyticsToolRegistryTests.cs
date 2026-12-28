using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Infrastructure.Providers.Mock;

namespace SitecoreIntelligence.Tests;

public class AnalyticsToolRegistryTests
{
    private static AnalyticsToolRegistry CreateRegistry() =>
        new(
            new MockAnalyticsProvider(),
            new MockSitecoreContentProvider(),
            new MockSitecoreXConnectProvider()
        );

    [Fact]
    public async Task ExecuteToolAsync_AllApprovedTools_ReturnValidEnvelopes()
    {
        var registry = CreateRegistry();

        foreach (var toolName in registry.ApprovedToolNames)
        {
            var envelope = await registry.ExecuteToolAsync(toolName, preset: "last_30_days");
            Assert.Equal(toolName, envelope.ToolName);
            Assert.True(envelope.IsMockData);
            Assert.NotNull(envelope.Data);
            Assert.Equal("Last 30 days", envelope.ReportingPeriod);
        }
    }

    [Fact]
    public async Task ExecuteToolAsync_UnapprovedTool_ThrowsArgumentException()
    {
        var registry = CreateRegistry();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            registry.ExecuteToolAsync("execute_raw_sql"));
    }

    [Theory]
    [InlineData("today", "Today")]
    [InlineData("yesterday", "Yesterday")]
    [InlineData("last_7_days", "Last 7 days")]
    [InlineData("last_90_days", "Last 90 days")]
    [InlineData("last_12_months", "Last 12 months")]
    public async Task ExecuteToolAsync_DatePresets_ResolveCorrectLabels(string preset, string expectedLabel)
    {
        var registry = CreateRegistry();
        var envelope = await registry.ExecuteToolAsync("get_traffic_summary", preset: preset);
        Assert.Equal(expectedLabel, envelope.ReportingPeriod);
    }

    [Fact]
    public async Task ExecuteToolAsync_CompareReportingPeriods_ReturnsMetricDeltas()
    {
        var registry = CreateRegistry();
        var envelope = await registry.ExecuteToolAsync("compare_reporting_periods", preset: "last_30_days");

        var comparison = Assert.IsType<PeriodComparisonDto>(envelope.Data);
        Assert.NotEmpty(comparison.Metrics);
        Assert.Contains(comparison.Metrics, m => m.MetricName == "Total Visits" && m.IsAvailable);
    }
}
