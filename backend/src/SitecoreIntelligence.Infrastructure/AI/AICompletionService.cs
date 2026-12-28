using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.AI;

public class AICompletionService : IAICompletionService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AICompletionService> _logger;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_configuration["OpenAI:ApiKey"]) ||
        !string.IsNullOrWhiteSpace(_configuration["Gemini:ApiKey"]);

    public AICompletionService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AICompletionService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<string?> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        bool expectJson = true,
        CancellationToken ct = default)
    {
        var openAiKey = _configuration["OpenAI:ApiKey"];
        if (!string.IsNullOrWhiteSpace(openAiKey))
        {
            try
            {
                return await CallOpenAIAsync(openAiKey, systemPrompt, userPrompt, expectJson, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "OpenAI completion failed.");
            }
        }

        var geminiKey = _configuration["Gemini:ApiKey"];
        if (!string.IsNullOrWhiteSpace(geminiKey))
        {
            try
            {
                return await CallGeminiAsync(geminiKey, systemPrompt, userPrompt, expectJson, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Gemini completion failed.");
            }
        }

        return null;
    }

    private async Task<string?> CallOpenAIAsync(
        string apiKey,
        string systemPrompt,
        string userPrompt,
        bool expectJson,
        CancellationToken ct)
    {
        var model = _configuration["OpenAI:Model"] ?? "gpt-4o-mini";
        var client = _httpClientFactory.CreateClient("OpenAI");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        object body = expectJson
            ? new
            {
                model,
                temperature = 0.2,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            }
            : new
            {
                model,
                temperature = 0.3,
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                }
            };

        using var resp = await client.PostAsJsonAsync("https://api.openai.com/v1/chat/completions", body, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();
    }

    private async Task<string?> CallGeminiAsync(
        string apiKey,
        string systemPrompt,
        string userPrompt,
        bool expectJson,
        CancellationToken ct)
    {
        var primaryModel = _configuration["Gemini:Model"] ?? "gemini-3.8-flash";
        var modelsToTry = primaryModel.Equals("gemini-2.5-flash", StringComparison.OrdinalIgnoreCase)
            ? new[] { primaryModel }
            : new[] { primaryModel, "gemini-2.5-flash" };

        var client = _httpClientFactory.CreateClient("Gemini");
        var generationConfig = expectJson
            ? new Dictionary<string, object> { ["temperature"] = 0.2, ["responseMimeType"] = "application/json" }
            : new Dictionary<string, object> { ["temperature"] = 0.3 };

        var body = new
        {
            systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = userPrompt } } } },
            generationConfig
        };

        HttpResponseMessage? lastResp = null;
        foreach (var model in modelsToTry)
        {
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";
            for (var attempt = 0; attempt < 2; attempt++)
            {
                lastResp?.Dispose();
                lastResp = await client.PostAsJsonAsync(endpoint, body, ct);
                if (lastResp.IsSuccessStatusCode)
                {
                    using var doc = await JsonDocument.ParseAsync(await lastResp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                    lastResp.Dispose();
                    return doc.RootElement
                        .GetProperty("candidates")[0]
                        .GetProperty("content")
                        .GetProperty("parts")[0]
                        .GetProperty("text")
                        .GetString();
                }

                var status = (int)lastResp.StatusCode;
                if (status != 503 && status != 429 && status != 404)
                {
                    lastResp.EnsureSuccessStatusCode();
                }

                _logger.LogWarning("Gemini model {Model} returned HTTP {Status}; retrying/falling back.", model, status);
                if (attempt == 0 && status is 503 or 429)
                {
                    await Task.Delay(1200, ct);
                }
                else
                {
                    break;
                }
            }
        }

        lastResp?.EnsureSuccessStatusCode();
        return null;
    }
}
