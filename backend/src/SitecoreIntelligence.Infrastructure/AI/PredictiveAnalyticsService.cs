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
        var n = trends.Count;
        var visits = trends.Select(t => (double)t.Visits).ToArray();
        var conversions = trends.Select(t => (double)t.GoalConversions).ToArray();
        var totalVisits = visits.Sum();
        var convRate = totalVisits > 0 ? conversions.Sum() / totalVisits : 0;

        // Fit linear trend + day-of-week seasonal factors on holdout split
        var split = Math.Max(4, (int)(n * 0.8));
        var (slope, intercept, dowFactors) = FitTrendAndSeasonality(visits[..split]);

        double? mae = null;
        double? r2 = null;
        if (n - split >= 2)
        {
            var actuals = visits[split..];
            var preds = Enumerable.Range(split, n - split)
                .Select(i => Math.Max(0, (intercept + slope * i) * dowFactors[i % 7]))
                .ToArray();
            mae = Math.Round(actuals.Zip(preds, (a, p) => Math.Abs(a - p)).Average(), 2);
            var meanActual = actuals.Average();
            var ssTot = actuals.Sum(a => Math.Pow(a - meanActual, 2));
            var ssRes = actuals.Zip(preds, (a, p) => Math.Pow(a - p, 2)).Sum();
            r2 = ssTot > 0 ? Math.Round(1.0 - (ssRes / ssTot), 4) : 0.0;
        }

        // Refit on full series for forward forecast
        (slope, intercept, dowFactors) = FitTrendAndSeasonality(visits);
        var errorBand = mae ?? Math.Max(1.0, visits.Average() * 0.15);
        var lastDate = DateTime.Parse(trends[^1].Date);
        var forecast = new List<ForecastPointDto>();

        for (var i = 1; i <= horizonDays; i++)
        {
            var idx = n - 1 + i;
            var predVisits = (long)Math.Max(0, Math.Round((intercept + slope * idx) * dowFactors[idx % 7]));
            var predConv = (long)Math.Max(0, Math.Round(predVisits * convRate));
            forecast.Add(new ForecastPointDto(
                lastDate.AddDays(i).ToString("yyyy-MM-dd"),
                predVisits,
                predConv,
                (long)Math.Max(0, Math.Round(predVisits - errorBand)),
                (long)Math.Round(predVisits + errorBand)
            ));
        }

        return new PredictiveForecastDto(
            ModelVersion: "linear-seasonality-csharp-v1.0",
            TrainingPeriod: $"{trends[0].Date} to {trends[^1].Date} ({n} points)",
            PredictionDateUtc: DateTime.UtcNow,
            IsReliable: n >= 14,
            IsMockData: _analyticsProvider.IsMockData,
            UsedPythonEngine: false,
            Evaluation: new ModelEvaluationDto(mae, r2),
            Forecast: forecast,
            Limitations:
            [
                "Running native C# trend + 7-day seasonality forecaster (Python scikit-learn not installed on host).",
                "Forecast assumes historical weekly seasonality continues without major unscheduled campaign shocks."
            ]
        );
    }

    private static (double Slope, double Intercept, double[] DowFactors) FitTrendAndSeasonality(double[] y)
    {
        var n = y.Length;
        var xMean = (n - 1) / 2.0;
        var yMean = y.Average();

        double num = 0, den = 0;
        for (var i = 0; i < n; i++)
        {
            num += (i - xMean) * (y[i] - yMean);
            den += (i - xMean) * (i - xMean);
        }

        var slope = den > 0 ? num / den : 0;
        var intercept = yMean - slope * xMean;

        var dowSums = new double[7];
        var dowCounts = new int[7];
        for (var i = 0; i < n; i++)
        {
            var baseVal = Math.Max(1.0, intercept + slope * i);
            dowSums[i % 7] += y[i] / baseVal;
            dowCounts[i % 7]++;
        }

        var dowFactors = Enumerable.Range(0, 7)
            .Select(d => dowCounts[d] > 0 ? Math.Clamp(dowSums[d] / dowCounts[d], 0.4, 2.0) : 1.0)
            .ToArray();

        return (slope, intercept, dowFactors);
    }
}
