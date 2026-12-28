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

        var modelsToTry = new List<string> { primaryModel };
        var triedDiscovered = false;
        HttpResponseMessage? lastResp = null;

        for (var m = 0; m < modelsToTry.Count; m++)
        {
            var model = modelsToTry[m];
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={Uri.EscapeDataString(apiKey)}";

            for (var attempt = 0; attempt < 2; attempt++)
            {
                lastResp?.Dispose();
                using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                attemptCts.CancelAfter(TimeSpan.FromSeconds(15));
                try
                {
                    lastResp = await client.PostAsJsonAsync(endpoint, body, attemptCts.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    _logger.LogWarning("Gemini model {Model} timed out after 15s; falling back.", model);
                    break;
                }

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
                if (status != 503 && status != 429 && status != 404 && status != 400)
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

            if (!triedDiscovered)
            {
                triedDiscovered = true;
                var discovered = await DiscoverGeminiModelsAsync(client, apiKey, ct);
                foreach (var d in discovered)
                {
                    if (!modelsToTry.Contains(d, StringComparer.OrdinalIgnoreCase))
                    {
                        modelsToTry.Add(d);
                    }
                }
            }
        }

        lastResp?.EnsureSuccessStatusCode();
        return null;
    }

    private async Task<List<string>> DiscoverGeminiModelsAsync(HttpClient client, string apiKey, CancellationToken ct)
    {
        var result = new List<string>();
        try
        {
            using var resp = await client.GetAsync($"https://generativelanguage.googleapis.com/v1beta/models?key={Uri.EscapeDataString(apiKey)}", ct);
            if (!resp.IsSuccessStatusCode) return result;

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("models", out var models)) return result;

            foreach (var m in models.EnumerateArray())
            {
                var name = m.TryGetProperty("name", out var nEl) ? nEl.GetString() : null;
                if (string.IsNullOrWhiteSpace(name)) continue;
                var shortName = name.StartsWith("models/", StringComparison.OrdinalIgnoreCase) ? name["models/".Length..] : name;

                var supportsGenerate = m.TryGetProperty("supportedGenerationMethods", out var methods) &&
                    methods.EnumerateArray().Any(x => string.Equals(x.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase));

                if (!supportsGenerate) continue;
                var lower = shortName.ToLowerInvariant();
                if (!lower.Contains("flash")) continue;
                if (lower.Contains("tts") || lower.Contains("image") || lower.Contains("audio") ||
                    lower.Contains("robotics") || lower.Contains("computer") || lower.Contains("embedding"))
                {
                    continue;
                }

                result.Add(shortName);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to list Gemini models.");
        }

        return result
            .OrderBy(n => n.Contains("preview", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .ThenBy(n => n.Contains("lite", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .Take(4)
            .ToList();
    }
}
