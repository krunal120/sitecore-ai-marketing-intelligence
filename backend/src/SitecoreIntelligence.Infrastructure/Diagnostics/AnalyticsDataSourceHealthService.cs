using System.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Domain.Enums;
using SitecoreIntelligence.Infrastructure.Persistence;
using SitecoreIntelligence.Infrastructure.Providers.Sitecore;

namespace SitecoreIntelligence.Infrastructure.Diagnostics;

public class AnalyticsDataSourceHealthService : IAnalyticsDataSourceHealth
{
    private readonly AppDbContext _dbContext;
    private readonly IAnalyticsProvider _analyticsProvider;
    private readonly IConfiguration _configuration;

    public AnalyticsDataSourceHealthService(
        AppDbContext dbContext,
        IAnalyticsProvider analyticsProvider,
        IConfiguration configuration)
    {
        _dbContext = dbContext;
        _analyticsProvider = analyticsProvider;
        _configuration = configuration;
    }

    public async Task<DiagnosticsOverviewDto> CheckAllSourcesAsync(CancellationToken ct = default)
    {
        var sources = new List<DataSourceStatusDto>();
        var now = DateTime.UtcNow;

        // 1. Application SQL Database
        var sw = Stopwatch.StartNew();
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(ct);
            sw.Stop();
            sources.Add(new DataSourceStatusDto(
                "Application SQL Database",
                DataSourceType.AppDatabase,
                canConnect ? ConnectionHealthStatus.Healthy : ConnectionHealthStatus.Unavailable,
                IsReadOnly: false,
                canConnect ? "Connected to isolated application database." : "Unable to connect to application database.",
                sw.ElapsedMilliseconds,
                now
            ));
        }
        catch (Exception ex)
        {
            sw.Stop();
            sources.Add(new DataSourceStatusDto(
                "Application SQL Database",
                DataSourceType.AppDatabase,
                ConnectionHealthStatus.Unavailable,
                IsReadOnly: false,
                $"Connection check failed: {ex.Message}",
                sw.ElapsedMilliseconds,
                now
            ));
        }

        // 2. Sitecore Connections (Reporting, Master, Web, xConnect, ReferenceData)
        sources.Add(await CheckSqlSourceAsync("Sitecore Reporting DB", DataSourceType.ReportingDb, _configuration["Sitecore:ReportingConnectionString"], now, ct));
        sources.Add(await CheckSqlSourceAsync("Sitecore Master DB", DataSourceType.MasterDb, _configuration["Sitecore:MasterConnectionString"], now, ct));
        sources.Add(await CheckSqlSourceAsync("Sitecore Web DB", DataSourceType.WebDb, _configuration["Sitecore:WebConnectionString"], now, ct));

        var xConnectUrl = _configuration["Sitecore:XConnectUrl"];
        sources.Add(await CheckXConnectSourceAsync(xConnectUrl, now, ct));

        // 3. AI Provider Configuration (OpenAI / Gemini)
        var openAiKey = _configuration["OpenAI:ApiKey"];
        var geminiKey = _configuration["Gemini:ApiKey"];
        var hasAiKey = !string.IsNullOrWhiteSpace(openAiKey) || !string.IsNullOrWhiteSpace(geminiKey);
        var aiMessage = !string.IsNullOrWhiteSpace(openAiKey)
            ? "OpenAI API key configured."
            : !string.IsNullOrWhiteSpace(geminiKey)
                ? "Google Gemini API key configured."
                : "No OpenAI or Gemini API key configured (AI Assistant uses deterministic fallback).";

        sources.Add(new DataSourceStatusDto(
            "AI LLM Provider (OpenAI / Gemini)",
            DataSourceType.OpenAI,
            hasAiKey ? ConnectionHealthStatus.Healthy : ConnectionHealthStatus.NotConfigured,
            IsReadOnly: true,
            aiMessage,
            0,
            now
        ));

        return new DiagnosticsOverviewDto(
            ActiveProvider: _analyticsProvider.ProviderName,
            IsMockMode: _analyticsProvider.IsMockData,
            EnvironmentName: Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production",
            CheckedAtUtc: now,
            Sources: sources
        );
    }

    private async Task<DataSourceStatusDto> CheckSqlSourceAsync(
        string name,
        DataSourceType type,
        string? connectionString,
        DateTime checkedAt,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return new DataSourceStatusDto(
                name,
                type,
                ConnectionHealthStatus.NotConfigured,
                IsReadOnly: true,
                _analyticsProvider.IsMockData
                    ? "Simulated by MockAnalyticsProvider in Development."
                    : "Connection string is not configured.",
                0,
                checkedAt
            );
        }

        var sw = Stopwatch.StartNew();
        try
        {
            await using var conn = new SqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await using var cmd = new SqlCommand("SELECT 1", conn);
            cmd.CommandTimeout = 5;
            await cmd.ExecuteScalarAsync(ct);
            sw.Stop();
            return new DataSourceStatusDto(name, type, ConnectionHealthStatus.Healthy, true, "Read-only SQL connection verified.", sw.ElapsedMilliseconds, checkedAt);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new DataSourceStatusDto(name, type, ConnectionHealthStatus.Unavailable, true, $"Connection failed: {ex.Message}", sw.ElapsedMilliseconds, checkedAt);
        }
    }

    private async Task<DataSourceStatusDto> CheckXConnectSourceAsync(
        string? xConnectUrl,
        DateTime checkedAt,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(xConnectUrl))
        {
            return new DataSourceStatusDto(
                "Sitecore xConnect Service",
                DataSourceType.XConnect,
                ConnectionHealthStatus.NotConfigured,
                IsReadOnly: true,
                _analyticsProvider.IsMockData ? "Using Mock xConnect provider in Development." : "xConnect URL is not configured.",
                0,
                checkedAt
            );
        }

        var sw = Stopwatch.StartNew();
        try
        {
            using var client = SitecoreXConnectProvider.CreateClient(_configuration);
            client.DefaultRequestHeaders.Accept.Clear();
            using var resp = await client.GetAsync($"{xConnectUrl.TrimEnd('/')}/odata/$metadata", ct);
            sw.Stop();

            return resp.IsSuccessStatusCode
                ? new DataSourceStatusDto("Sitecore xConnect Service", DataSourceType.XConnect, ConnectionHealthStatus.Healthy, true, "Read-only xConnect OData verified.", sw.ElapsedMilliseconds, checkedAt)
                : new DataSourceStatusDto("Sitecore xConnect Service", DataSourceType.XConnect, ConnectionHealthStatus.Degraded, true, $"xConnect returned HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase}).", sw.ElapsedMilliseconds, checkedAt);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new DataSourceStatusDto("Sitecore xConnect Service", DataSourceType.XConnect, ConnectionHealthStatus.Unavailable, true, $"xConnect connection failed: {ex.Message}", sw.ElapsedMilliseconds, checkedAt);
        }
    }
}
