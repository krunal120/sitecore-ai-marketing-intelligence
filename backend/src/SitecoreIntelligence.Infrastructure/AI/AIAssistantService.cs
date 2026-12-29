using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;
using SitecoreIntelligence.Domain.Entities;
using SitecoreIntelligence.Infrastructure.Persistence;

namespace SitecoreIntelligence.Infrastructure.AI;

public class AIAssistantService : IAIAssistantService
{
    private readonly AppDbContext _dbContext;
    private readonly IAnalyticsToolExecutor _toolExecutor;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AIAssistantService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public AIAssistantService(
        AppDbContext dbContext,
        IAnalyticsToolExecutor toolExecutor,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AIAssistantService> logger)
    {
        _dbContext = dbContext;
        _toolExecutor = toolExecutor;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<AskAssistantResponse> AskAsync(Guid userId, AskAssistantRequest request, CancellationToken ct = default)
    {
        var conversation = await LoadOrCreateConversationAsync(userId, request, ct);

        var userMsg = new AIConversationMessage
        {
            ConversationId = conversation.Id,
            Role = "user",
            Content = request.Question.Trim()
        };
        _dbContext.AIConversationMessages.Add(userMsg);

        var openAiKey = _configuration["OpenAI:ApiKey"];
        var geminiKey = _configuration["Gemini:ApiKey"];
        AIStructuredResponseDto structured;

        if (!string.IsNullOrWhiteSpace(openAiKey))
        {
            try
            {
                structured = await ExecuteWithOpenAIAsync(openAiKey, conversation, request, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OpenAI call failed; falling back to deterministic analytics summary.");
                structured = await ExecuteDeterministicFallbackAsync(
                    request,
                    $"OpenAI request failed ({ex.Message}); displaying deterministic analysis from validated analytics tools.",
                    ct);
            }
        }
        else if (!string.IsNullOrWhiteSpace(geminiKey))
        {
            try
            {
                structured = await ExecuteWithGeminiAsync(geminiKey, conversation, request, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gemini call failed; falling back to deterministic analytics summary.");
                structured = await ExecuteDeterministicFallbackAsync(
                    request,
                    $"Gemini request failed ({ex.Message}); displaying deterministic analysis from validated analytics tools.",
                    ct);
            }
        }
        else
        {
            structured = await ExecuteDeterministicFallbackAsync(
                request,
                "Neither OpenAI:ApiKey nor Gemini:ApiKey is configured; displaying deterministic analysis from validated analytics tools.",
                ct);
        }

        var assistantMsg = new AIConversationMessage
        {
            ConversationId = conversation.Id,
            Role = "assistant",
            Content = structured.Answer,
            StructuredResponseJson = JsonSerializer.Serialize(structured, JsonOptions)
        };
        _dbContext.AIConversationMessages.Add(assistantMsg);

        conversation.UpdatedAtUtc = DateTime.UtcNow;
        _dbContext.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            SitecoreInstanceId = request.SitecoreInstanceId,
            Action = "AIAssistantQuery",
            Resource = "AIAssistant",
            Details = $"Question length={request.Question.Length}; UsedOpenAI={structured.UsedOpenAI}; IsMock={structured.IsMockData}"
        });

        await _dbContext.SaveChangesAsync(ct);

        return new AskAssistantResponse(conversation.Id, conversation.Title, assistantMsg.Id, structured);
    }

    public async Task<IReadOnlyList<AIConversationSummaryDto>> GetConversationsAsync(Guid userId, CancellationToken ct = default)
    {
        return await _dbContext.AIConversations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.UpdatedAtUtc)
            .Select(c => new AIConversationSummaryDto(c.Id, c.Title, c.CreatedAtUtc, c.UpdatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<AIConversationDetailDto?> GetConversationAsync(Guid userId, Guid conversationId, CancellationToken ct = default)
    {
        var conv = await _dbContext.AIConversations
            .AsNoTracking()
            .Include(c => c.Messages.OrderBy(m => m.CreatedAtUtc))
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);

        if (conv is null) return null;

        var msgs = conv.Messages.Select(m =>
        {
            AIStructuredResponseDto? parsed = null;
            if (!string.IsNullOrWhiteSpace(m.StructuredResponseJson))
            {
                try { parsed = JsonSerializer.Deserialize<AIStructuredResponseDto>(m.StructuredResponseJson, JsonOptions); }
                catch { /* ignore malformed history */ }
            }
            return new AIConversationMessageDto(m.Id, m.Role, m.Content, parsed, m.CreatedAtUtc);
        }).ToList();

        return new AIConversationDetailDto(conv.Id, conv.Title, conv.CreatedAtUtc, conv.UpdatedAtUtc, msgs);
    }

    public async Task<bool> DeleteConversationAsync(Guid userId, Guid conversationId, CancellationToken ct = default)
    {
        var conv = await _dbContext.AIConversations
            .FirstOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);

        if (conv is null) return false;
        _dbContext.AIConversations.Remove(conv);
        await _dbContext.SaveChangesAsync(ct);
        return true;
    }

    private async Task<AIConversation> LoadOrCreateConversationAsync(Guid userId, AskAssistantRequest request, CancellationToken ct)
    {
        if (request.ConversationId.HasValue)
        {
            var existing = await _dbContext.AIConversations
                .Include(c => c.Messages.OrderByDescending(m => m.CreatedAtUtc).Take(8))
                .FirstOrDefaultAsync(c => c.Id == request.ConversationId.Value && c.UserId == userId, ct);
            if (existing is not null) return existing;
        }

        var title = request.Question.Trim();
        if (title.Length > 60) title = title[..57] + "...";

        var created = new AIConversation
        {
            UserId = userId,
            SitecoreInstanceId = request.SitecoreInstanceId ?? Guid.Empty,
            Title = title
        };
        _dbContext.AIConversations.Add(created);
        await _dbContext.SaveChangesAsync(ct);
        return created;
    }

    private async Task<AIStructuredResponseDto> ExecuteWithOpenAIAsync(
        string apiKey,
        AIConversation conversation,
        AskAssistantRequest request,
        CancellationToken ct)
    {
        var model = _configuration["OpenAI:Model"] ?? "gpt-4o-mini";
        var client = _httpClientFactory.CreateClient("OpenAI");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var messages = new List<object>
        {
            new
            {
                role = "system",
                content = """
                    You are an enterprise Sitecore XP 10.5 AI Marketing Intelligence Assistant.
                    Always retrieve real metrics by calling the provided analytics tools before answering.
                    Never invent or fabricate numbers.
                    After gathering tool data, respond ONLY with valid JSON matching this schema:
                    {
                      "answer": "Clear natural-language explanation grounded in the retrieved metrics",
                      "reportingPeriod": "Human-readable reporting period",
                      "insights": ["Evidence-based insight 1", "..."],
                      "recommendations": ["Actionable marketing recommendation 1", "..."],
                      "visualization": {
                        "type": "bar | line | pie | table",
                        "title": "Chart title",
                        "xKey": "categoryFieldName",
                        "yKey": "numericFieldName",
                        "data": [ { "categoryFieldName": "Label", "numericFieldName": 123 } ]
                      },
                      "dataSources": ["Provider name"],
                      "limitations": ["Any data limitations"]
                    }
                    """
            }
        };

        foreach (var hist in conversation.Messages.OrderBy(m => m.CreatedAtUtc).TakeLast(6))
        {
            messages.Add(new { role = hist.Role, content = hist.Content });
        }
        messages.Add(new { role = "user", content = $"{request.Question} (Default preset if unspecified: {request.Preset ?? "last_30_days"})" });

        var tools = _toolExecutor.ApprovedToolNames.Select(name => new
        {
            type = "function",
            function = new
            {
                name,
                description = $"Retrieve validated Sitecore analytics for {name}.",
                parameters = new
                {
                    type = "object",
                    properties = new
                    {
                        preset = new { type = "string", description = "today, yesterday, last_7_days, last_30_days, last_90_days, last_12_months" },
                        top = new { type = "integer", description = "Maximum items to return (1-50)" }
                    }
                }
            }
        }).ToArray();

        bool isMock = false;
        var sources = new HashSet<string>();

        for (var round = 0; round < 4; round++)
        {
            var payload = new
            {
                model,
                messages,
                tools,
                tool_choice = "auto",
                response_format = new { type = "json_object" }
            };

            using var resp = await client.PostAsJsonAsync("https://api.openai.com/v1/chat/completions", payload, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            var choice = doc.RootElement.GetProperty("choices")[0].GetProperty("message");

            if (choice.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.GetArrayLength() > 0)
            {
                messages.Add(JsonSerializer.Deserialize<object>(choice.GetRawText())!);
                foreach (var call in toolCalls.EnumerateArray())
                {
                    var callId = call.GetProperty("id").GetString()!;
                    var fnName = call.GetProperty("function").GetProperty("name").GetString()!;
                    var argsJson = call.GetProperty("function").GetProperty("arguments").GetString() ?? "{}";
                    using var argsDoc = JsonDocument.Parse(argsJson);

                    var preset = argsDoc.RootElement.TryGetProperty("preset", out var pEl) ? pEl.GetString() : request.Preset;
                    var top = argsDoc.RootElement.TryGetProperty("top", out var tEl) && tEl.TryGetInt32(out var tVal) ? tVal : 10;

                    var toolResult = await _toolExecutor.ExecuteToolAsync(fnName, preset, null, null, null, top, request.SitecoreInstanceId, ct);
                    isMock = toolResult.IsMockData;
                    sources.Add(toolResult.ProviderName);

                    messages.Add(new
                    {
                        role = "tool",
                        tool_call_id = callId,
                        content = JsonSerializer.Serialize(toolResult, JsonOptions)
                    });
                }
                continue;
            }

            var content = choice.GetProperty("content").GetString() ?? "{}";
            var parsed = JsonSerializer.Deserialize<AIStructuredResponseDto>(content, JsonOptions);
            if (parsed is not null)
            {
                return parsed with
                {
                    IsMockData = isMock,
                    UsedOpenAI = true,
                    DataSources = sources.Count > 0 ? sources.ToList() : parsed.DataSources
                };
            }
        }

        return await ExecuteDeterministicFallbackAsync(request, "OpenAI did not return a final structured response; showing deterministic summary.", ct);
    }

    private async Task<AIStructuredResponseDto> ExecuteWithGeminiAsync(
        string apiKey,
        AIConversation conversation,
        AskAssistantRequest request,
        CancellationToken ct)
    {
        var model = _configuration["Gemini:Model"] ?? "gemini-3.1-flash-lite";
        var client = _httpClientFactory.CreateClient("Gemini");
        var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";

        var contents = new List<object>();
        foreach (var hist in conversation.Messages.OrderBy(m => m.CreatedAtUtc).TakeLast(6))
        {
            contents.Add(new
            {
                role = hist.Role == "assistant" ? "model" : "user",
                parts = new[] { new { text = hist.Content } }
            });
        }
        contents.Add(new
        {
            role = "user",
            parts = new[] { new { text = $"{request.Question} (Default preset if unspecified: {request.Preset ?? "last_30_days"})" } }
        });

        var functionDeclarations = _toolExecutor.ApprovedToolNames.Select(name => new
        {
            name,
            description = $"Retrieve validated Sitecore analytics for {name}.",
            parameters = new
            {
                type = "OBJECT",
                properties = new
                {
                    preset = new { type = "STRING", description = "today, yesterday, last_7_days, last_30_days, last_90_days, last_12_months" },
                    top = new { type = "INTEGER", description = "Maximum items to return (1-50)" }
                }
            }
        }).ToArray();

        var systemText = """
            You are an enterprise Sitecore XP 10.5 AI Marketing Intelligence Assistant.
            Always retrieve real metrics by calling the provided analytics tools before answering.
            Never invent or fabricate numbers.
            After gathering tool data, respond ONLY with valid JSON matching this schema:
            {
              "answer": "Clear natural-language explanation grounded in the retrieved metrics",
              "reportingPeriod": "Human-readable reporting period",
              "insights": ["Evidence-based insight 1"],
              "recommendations": ["Actionable marketing recommendation 1"],
              "visualization": {
                "type": "bar",
                "title": "Chart title",
                "xKey": "categoryFieldName",
                "yKey": "numericFieldName",
                "data": [ { "categoryFieldName": "Label", "numericFieldName": 123 } ]
              },
              "dataSources": ["Provider name"],
              "limitations": ["Any data limitations"]
            }
            """;

        bool isMock = false;
        var sources = new HashSet<string>();

        for (var round = 0; round < 4; round++)
        {
            var payload = new
            {
                systemInstruction = new { parts = new[] { new { text = systemText } } },
                contents,
                tools = new[] { new { functionDeclarations } },
                generationConfig = new { responseMimeType = "application/json" }
            };

            using var resp = await client.PostAsJsonAsync(endpoint, payload, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);

            var candidate = doc.RootElement.GetProperty("candidates")[0];
            var modelContent = candidate.GetProperty("content");
            var parts = modelContent.GetProperty("parts");

            var functionCalls = parts.EnumerateArray()
                .Where(p => p.TryGetProperty("functionCall", out _))
                .ToList();

            if (functionCalls.Count > 0)
            {
                contents.Add(JsonSerializer.Deserialize<object>(modelContent.GetRawText())!);
                var responseParts = new List<object>();

                foreach (var fcPart in functionCalls)
                {
                    var fc = fcPart.GetProperty("functionCall");
                    var fnName = fc.GetProperty("name").GetString()!;
                    var preset = request.Preset;
                    var top = 10;

                    if (fc.TryGetProperty("args", out var argsEl))
                    {
                        if (argsEl.TryGetProperty("preset", out var pEl) && pEl.ValueKind == JsonValueKind.String)
                            preset = pEl.GetString();
                        if (argsEl.TryGetProperty("top", out var tEl) && tEl.TryGetInt32(out var tVal))
                            top = tVal;
                    }

                    var toolResult = await _toolExecutor.ExecuteToolAsync(fnName, preset, null, null, null, top, request.SitecoreInstanceId, ct);
                    isMock = toolResult.IsMockData;
                    sources.Add(toolResult.ProviderName);

                    responseParts.Add(new
                    {
                        functionResponse = new
                        {
                            name = fnName,
                            response = new { result = toolResult }
                        }
                    });
                }

                contents.Add(new { role = "user", parts = responseParts });
                continue;
            }

            var textPart = parts.EnumerateArray().FirstOrDefault(p => p.TryGetProperty("text", out _));
            if (textPart.ValueKind != JsonValueKind.Undefined)
            {
                var rawJson = textPart.GetProperty("text").GetString() ?? "{}";
                var parsed = JsonSerializer.Deserialize<AIStructuredResponseDto>(rawJson, JsonOptions);
                if (parsed is not null)
                {
                    return parsed with
                    {
                        IsMockData = isMock,
                        UsedOpenAI = true,
                        DataSources = sources.Count > 0 ? sources.ToList() : parsed.DataSources
                    };
                }
            }
        }

        return await ExecuteDeterministicFallbackAsync(request, "Gemini did not return a final structured response; showing deterministic summary.", ct);
    }

    private async Task<AIStructuredResponseDto> ExecuteDeterministicFallbackAsync(
        AskAssistantRequest request,
        string limitationNote,
        CancellationToken ct)
    {
        var q = request.Question.ToLowerInvariant();
        var preset = request.Preset ?? "last_30_days";

        if (q.Contains("campaign"))
        {
            var env = await _toolExecutor.ExecuteToolAsync("get_campaign_performance", preset, null, null, null, 10, request.SitecoreInstanceId, ct);
            var campaigns = (IReadOnlyList<CampaignPerformanceDto>)env.Data;
            var best = campaigns.OrderByDescending(c => c.GoalConversions).First();
            var low = campaigns.OrderBy(c => c.ConversionRatePercent).First();

            return new AIStructuredResponseDto(
                Answer: $"I analyzed your campaign performance for {env.ReportingPeriod}. '{best.CampaignName}' ({best.Channel}) generated the highest conversions ({best.GoalConversions:N0} at {best.ConversionRatePercent:F2}% conversion rate), while '{low.CampaignName}' has the lowest conversion rate ({low.ConversionRatePercent:F2}%).",
                ReportingPeriod: env.ReportingPeriod,
                Insights:
                [
                    $"Top converting campaign: {best.CampaignName} with {best.GoalConversions:N0} goal conversions.",
                    $"Lowest conversion rate: {low.CampaignName} ({low.ConversionRatePercent:F2}% across {low.Visits:N0} visits)."
                ],
                Recommendations:
                [
                    $"Reallocate incremental budget toward {best.CampaignName} and replicate its messaging.",
                    $"Audit landing pages and audience targeting for {low.CampaignName} to improve conversion efficiency."
                ],
                Visualization: new AIVisualizationDto(
                    "bar",
                    "Campaign Goal Conversions",
                    "name",
                    "conversions",
                    campaigns.Select(c => new Dictionary<string, object?>
                    {
                        ["name"] = c.CampaignName,
                        ["conversions"] = c.GoalConversions,
                        ["visits"] = c.Visits
                    }).ToList()
                ),
                DataSources: env.DataSources,
                Limitations: env.Limitations.Concat([limitationNote]).ToList(),
                IsMockData: env.IsMockData,
                UsedOpenAI: false
            );
        }

        if (q.Contains("page") || q.Contains("engagement") || q.Contains("exit") || q.Contains("content") || q.Contains("improve"))
        {
            var env = await _toolExecutor.ExecuteToolAsync("get_page_performance", preset, null, null, null, 10, request.SitecoreInstanceId, ct);
            var pages = (IReadOnlyList<PagePerformanceDto>)env.Data;
            var avgEng = pages.Average(p => p.EngagementScore);
            var underperforming = pages.Where(p => p.Visits >= 100 && p.EngagementScore < 45).OrderByDescending(p => p.Visits).ToList();
            var targetList = underperforming.Count > 0 ? underperforming : pages.OrderBy(p => p.EngagementScore).Take(4).ToList();

            return new AIStructuredResponseDto(
                Answer: $"I analyzed {pages.Count} pages for {env.ReportingPeriod} (site average engagement score: {avgEng:F1}). I identified {targetList.Count} pages with notable traffic but below-average engagement, led by '{targetList[0].PageName}' ({targetList[0].Url}) with {targetList[0].Visits:N0} visits and an engagement score of {targetList[0].EngagementScore:F1}.",
                ReportingPeriod: env.ReportingPeriod,
                Insights: targetList.Select(p =>
                    $"{p.PageName} ({p.Url}): {p.Visits:N0} visits, engagement {p.EngagementScore:F1} (vs {avgEng:F1} avg), exit rate {p.ExitRatePercent:F1}%."
                ).ToList(),
                Recommendations:
                [
                    "Add clearer above-the-fold CTAs and internal links to high-converting pages on underperforming high-traffic pages.",
                    "Refresh content relevance and reduce page friction on pages with >50% bounce/exit rates."
                ],
                Visualization: new AIVisualizationDto(
                    "bar",
                    "Page Visits vs Engagement Score",
                    "name",
                    "engagementScore",
                    targetList.Select(p => new Dictionary<string, object?>
                    {
                        ["name"] = p.PageName,
                        ["engagementScore"] = p.EngagementScore,
                        ["visits"] = p.Visits
                    }).ToList()
                ),
                DataSources: env.DataSources,
                Limitations: env.Limitations.Concat([limitationNote]).ToList(),
                IsMockData: env.IsMockData,
                UsedOpenAI: false
            );
        }

        if (q.Contains("compar") || q.Contains("chang") || q.Contains("previous"))
        {
            var env = await _toolExecutor.ExecuteToolAsync("compare_reporting_periods", preset, null, null, null, 10, request.SitecoreInstanceId, ct);
            var cmp = (PeriodComparisonDto)env.Data;

            return new AIStructuredResponseDto(
                Answer: $"I compared {cmp.CurrentPeriodLabel} against {cmp.PreviousPeriodLabel}. Overall traffic and engagement improved across key metrics.",
                ReportingPeriod: env.ReportingPeriod,
                Insights: cmp.Metrics.Where(m => m.IsAvailable).Select(m =>
                    $"{m.MetricName}: {m.CurrentValue:N2} vs {m.PreviousValue:N2} ({(m.PercentChange >= 0 ? "+" : "")}{m.PercentChange:F1}%)."
                ).ToList(),
                Recommendations:
                [
                    "Investigate why conversion rate shifted relative to visit growth and optimize top landing page funnels."
                ],
                Visualization: new AIVisualizationDto(
                    "bar",
                    "Period Comparison (% Change)",
                    "metric",
                    "percentChange",
                    cmp.Metrics.Where(m => m.IsAvailable).Select(m => new Dictionary<string, object?>
                    {
                        ["metric"] = m.MetricName,
                        ["percentChange"] = m.PercentChange ?? 0
                    }).ToList()
                ),
                DataSources: env.DataSources,
                Limitations: env.Limitations.Concat([limitationNote]).ToList(),
                IsMockData: env.IsMockData,
                UsedOpenAI: false
            );
        }

        // Default: Traffic Summary + Sources
        var summaryEnv = await _toolExecutor.ExecuteToolAsync("get_traffic_summary", preset, null, null, null, 10, request.SitecoreInstanceId, ct);
        var sourcesEnv = await _toolExecutor.ExecuteToolAsync("get_traffic_sources", preset, null, null, null, 10, request.SitecoreInstanceId, ct);
        var kpis = (KpiComparisonDto)summaryEnv.Data;
        var trafficSources = (IReadOnlyList<TrafficSourceDto>)sourcesEnv.Data;
        var topSource = trafficSources.OrderByDescending(s => s.Visits).First();

        return new AIStructuredResponseDto(
            Answer: $"For {summaryEnv.ReportingPeriod}, your site recorded {kpis.TotalVisits.Value:N0} total visits ({kpis.VisitsChangePercent:+0.0;-0.0}% vs previous period), {kpis.GoalConversions.Value:N0} goal conversions ({kpis.ConversionRatePercent.Value:F2}% conversion rate), and an average engagement score of {kpis.AvgEngagementScore.Value:F1}. {topSource.Source} is your largest acquisition channel ({topSource.SharePercent:F1}% of visits).",
            ReportingPeriod: summaryEnv.ReportingPeriod,
            Insights:
            [
                $"Total Visits: {kpis.TotalVisits.Value:N0} | Unique Visitors: {kpis.UniqueVisitors.Value:N0} | Page Views: {kpis.PageViews.Value:N0}.",
                $"Top Traffic Source: {topSource.Source} ({topSource.Visits:N0} visits, {topSource.ConversionRatePercent:F2}% conversion rate)."
            ],
            Recommendations:
            [
                "Focus optimization efforts on high-traffic pages with below-average engagement to lift overall conversion rate.",
                "Scale high-converting channels (Paid Search & Organic Search) while auditing lower-converting referral traffic."
            ],
            Visualization: new AIVisualizationDto(
                "bar",
                "Visits by Traffic Source",
                "source",
                "visits",
                trafficSources.Select(s => new Dictionary<string, object?>
                {
                    ["source"] = s.Source,
                    ["visits"] = s.Visits,
                    ["conversions"] = s.GoalConversions
                }).ToList()
            ),
            DataSources: summaryEnv.DataSources,
            Limitations: summaryEnv.Limitations.Concat([limitationNote]).ToList(),
            IsMockData: summaryEnv.IsMockData,
            UsedOpenAI: false
        );
    }
}
