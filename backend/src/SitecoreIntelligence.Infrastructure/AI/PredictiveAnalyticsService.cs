using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;
using SitecoreIntelligence.Application.Services;

namespace SitecoreIntelligence.Infrastructure.AI;

public class PredictiveAnalyticsService : IPredictiveAnalyticsService
{
    private readonly IAnalyticsProvider _analyticsProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PredictiveAnalyticsService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public PredictiveAnalyticsService(
        IAnalyticsProvider analyticsProvider,
        IConfiguration configuration,
        ILogger<PredictiveAnalyticsService> logger)
    {
        _analyticsProvider = analyticsProvider;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<PredictiveForecastDto> ForecastTrafficAsync(
        int horizonDays = 14,
        Guid? instanceId = null,
        CancellationToken ct = default)
    {
        horizonDays = Math.Clamp(horizonDays, 7, 60);
        var (query, _) = DateRangeResolver.Resolve("last_90_days", null, null, instanceId);
        var trends = await _analyticsProvider.GetEngagementTrendsAsync(query, ct);

        if (trends.Count < 7)
        {
            return new PredictiveForecastDto(
                ModelVersion: "ridge-seasonality-v1.0",
                TrainingPeriod: $"{trends.Count} points",
                PredictionDateUtc: DateTime.UtcNow,
                IsReliable: false,
                IsMockData: _analyticsProvider.IsMockData,
                UsedPythonEngine: false,
                Evaluation: new ModelEvaluationDto(null, null),
                Forecast: Array.Empty<ForecastPointDto>(),
                Limitations: ["Insufficient historical data (minimum 7 observations required)."]
            );
        }

        var scriptPath = _configuration["PredictiveEngine:ScriptPath"] ?? FindScriptPath();
        var pythonExe = _configuration["PredictiveEngine:PythonExecutable"]
            ?? (scriptPath is not null
                ? Path.Combine(Path.GetDirectoryName(scriptPath)!, ".venv", "Scripts", "python.exe")
                : null);

        if (scriptPath is not null && pythonExe is not null && File.Exists(scriptPath) && File.Exists(pythonExe))
        {
            try
            {
                var pyResult = await RunPythonEngineAsync(pythonExe, scriptPath, trends, horizonDays, ct);
                if (pyResult is not null)
                {
                    return pyResult with
                    {
                        IsMockData = _analyticsProvider.IsMockData,
                        UsedPythonEngine = true
                    };
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Python scikit-learn engine failed; falling back to C# baseline forecaster.");
            }
        }

        return BuildBaselineForecast(trends, horizonDays);
    }

    private static string? FindScriptPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++)
        {
            var candidate = Path.Combine(dir.FullName, "ai-engine", "predictive_engine.py");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        return null;
    }

    private static async Task<PredictiveForecastDto?> RunPythonEngineAsync(
        string pythonExe,
        string scriptPath,
        IReadOnlyList<TrafficTrendPointDto> trends,
        int horizonDays,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            Arguments = $"\"{scriptPath}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start Python process.");
        var inputJson = JsonSerializer.Serialize(new { trends, horizonDays }, JsonOptions);
        await proc.StandardInput.WriteAsync(inputJson);
        proc.StandardInput.Close();

        var output = await proc.StandardOutput.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct);

        if (proc.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
        {
            return null;
        }

        return JsonSerializer.Deserialize<PredictiveForecastDto>(output, JsonOptions);
    }

    private PredictiveForecastDto BuildBaselineForecast(IReadOnlyList<TrafficTrendPointDto> trends, int horizonDays)
    {
        var avgVisits = trends.Average(t => t.Visits);
        var avgConv = trends.Average(t => t.GoalConversions);
        var lastDate = DateTime.Parse(trends[^1].Date);
        var forecast = new List<ForecastPointDto>();

        for (var i = 1; i <= horizonDays; i++)
        {
            var v = (long)Math.Round(avgVisits);
            var c = (long)Math.Round(avgConv);
            forecast.Add(new ForecastPointDto(
                lastDate.AddDays(i).ToString("yyyy-MM-dd"),
                v,
                c,
                (long)Math.Round(v * 0.85),
                (long)Math.Round(v * 1.15)
            ));
        }

        return new PredictiveForecastDto(
            ModelVersion: "baseline-moving-avg-v1.0",
            TrainingPeriod: $"{trends[0].Date} to {trends[^1].Date} ({trends.Count} points)",
            PredictionDateUtc: DateTime.UtcNow,
            IsReliable: false,
            IsMockData: _analyticsProvider.IsMockData,
            UsedPythonEngine: false,
            Evaluation: new ModelEvaluationDto(null, null),
            Forecast: forecast,
            Limitations: ["Python scikit-learn environment not active; displaying baseline moving-average projection."]
        );
    }
}
