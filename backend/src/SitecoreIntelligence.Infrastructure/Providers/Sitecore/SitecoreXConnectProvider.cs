using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.DTOs;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

/// <summary>
/// Strictly READ-ONLY Sitecore XP 10.5 xConnect OData provider (GET only, mutual-TLS client certificate).
/// Minimizes PII by querying only anonymized Interaction events (PageViewEvent / Goal) without Contact personal facets.
/// </summary>
public class SitecoreXConnectProvider : ISitecoreXConnectProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SitecoreXConnectProvider> _logger;
    private readonly ISitecoreConnectionResolver? _connectionResolver;

    public string ProviderName => "SitecoreXConnectProvider (Read-Only xConnect OData)";
    public bool IsMockData => false;

    public SitecoreXConnectProvider(
        IConfiguration configuration,
        ILogger<SitecoreXConnectProvider> logger,
        ISitecoreConnectionResolver? connectionResolver = null)
    {
        _configuration = configuration;
        _logger = logger;
        _connectionResolver = connectionResolver;
    }

    private Task<SitecoreConnectionSettings> ResolveSettingsAsync(Guid? instanceId, CancellationToken ct) =>
        _connectionResolver is not null
            ? _connectionResolver.ResolveAsync(instanceId, ct)
            : Task.FromResult(SitecoreConnectionResolver.FromConfiguration(_configuration));

    public async Task<IReadOnlyList<VisitorJourneySummaryDto>> GetVisitorJourneysAsync(
        DateRangeQuery query,
        CancellationToken ct = default)
    {
        var settings = await ResolveSettingsAsync(query.SitecoreInstanceId, ct);
        var baseUrl = settings.XConnectUrl?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return Array.Empty<VisitorJourneySummaryDto>();
        }

        try
        {
            using var client = CreateClient(settings, _configuration);
            var startIso = query.StartDateUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var url = $"{baseUrl}/odata/Interactions?$top=150&$filter=StartDateTime ge {startIso}&$select=Id,StartDateTime,EngagementValue,Events";

            using var resp = await client.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("xConnect OData returned {StatusCode}", resp.StatusCode);
                return Array.Empty<VisitorJourneySummaryDto>();
            }

            using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
            if (!doc.RootElement.TryGetProperty("value", out var interactions))
            {
                return Array.Empty<VisitorJourneySummaryDto>();
            }

            var pathGroups = new Dictionary<string, (List<string> Sequence, long Count, long Converted)>();

            foreach (var interaction in interactions.EnumerateArray())
            {
                if (!interaction.TryGetProperty("Events", out var events)) continue;

                var pages = new List<string>();
                var hasGoal = false;

                foreach (var ev in events.EnumerateArray())
                {
                    var odataType = ev.TryGetProperty("@odata.type", out var tEl) ? tEl.GetString() ?? "" : "";
                    if (odataType.Contains("PageViewEvent", StringComparison.OrdinalIgnoreCase))
                    {
                        var pageUrl = ev.TryGetProperty("Url", out var uEl) ? uEl.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(pageUrl) && !IsInternalSitecoreUrl(pageUrl))
                        {
                            pages.Add(pageUrl);
                        }
                    }
                    else if (odataType.Contains("Goal", StringComparison.OrdinalIgnoreCase))
                    {
                        hasGoal = true;
                    }
                }

                if (pages.Count == 0) continue;

                var key = string.Join(" -> ", pages);
                if (pathGroups.TryGetValue(key, out var existing))
                {
                    pathGroups[key] = (existing.Sequence, existing.Count + 1, existing.Converted + (hasGoal ? 1 : 0));
                }
                else
                {
                    pathGroups[key] = (pages, 1, hasGoal ? 1 : 0);
                }
            }

            return pathGroups.Values
                .OrderByDescending(g => g.Count)
                .Take(15)
                .Select((g, idx) => new VisitorJourneySummaryDto(
                    JourneyId: $"xc-jrn-{idx + 1}",
                    EntryPage: g.Sequence[0],
                    ExitPage: g.Sequence[^1],
                    PageSequence: g.Sequence,
                    VisitorCount: g.Count,
                    CompletionRatePercent: g.Count > 0 ? Math.Round((double)g.Converted / g.Count * 100, 1) : 0
                ))
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query xConnect OData interactions.");
            return Array.Empty<VisitorJourneySummaryDto>();
        }
    }

    public async Task<long?> GetUniqueVisitorsCountAsync(DateRangeQuery query, CancellationToken ct = default)
    {
        var settings = await ResolveSettingsAsync(query.SitecoreInstanceId, ct);
        var baseUrl = settings.XConnectUrl?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return null;
        }

        try
        {
            using var client = CreateClient(settings, _configuration);
            var startIso = query.StartDateUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
            var nextUrl = $"{baseUrl}/odata/Interactions?$top=200&$filter=StartDateTime ge {startIso}&$select=Id,StartDateTime&$expand=Contact($select=Id)";

            var distinctContacts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var page = 0; page < 10 && !string.IsNullOrWhiteSpace(nextUrl); page++)
            {
                using var resp = await client.GetAsync(nextUrl, ct);
                if (!resp.IsSuccessStatusCode)
                {
                    var errBody = await resp.Content.ReadAsStringAsync(ct);
                    _logger.LogWarning("xConnect OData Contact query returned {StatusCode}: {Body}", resp.StatusCode, errBody);
                    return page == 0 ? null : distinctContacts.Count;
                }

                using var doc = await JsonDocument.ParseAsync(await resp.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                if (doc.RootElement.TryGetProperty("value", out var interactions))
                {
                    foreach (var interaction in interactions.EnumerateArray())
                    {
                        if (interaction.TryGetProperty("StartDateTime", out var dtEl) &&
                            dtEl.TryGetDateTimeOffset(out var startDt) &&
                            startDt.UtcDateTime > query.EndDateUtc)
                        {
                            continue;
                        }

                        if (interaction.TryGetProperty("Contact", out var contactEl) &&
                            contactEl.ValueKind == JsonValueKind.Object &&
                            contactEl.TryGetProperty("Id", out var idEl) &&
                            idEl.ValueKind == JsonValueKind.String)
                        {
                            var id = idEl.GetString();
                            if (!string.IsNullOrWhiteSpace(id))
                            {
                                distinctContacts.Add(id);
                            }
                        }
                    }
                }

                nextUrl = doc.RootElement.TryGetProperty("@odata.nextLink", out var nextEl) && nextEl.ValueKind == JsonValueKind.String
                    ? new Uri(new Uri(baseUrl), nextEl.GetString()!).ToString()
                    : null;
            }

            return distinctContacts.Count;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query unique visitors from xConnect Contacts.");
            return null;
        }
    }

    public static HttpClient CreateClient(IConfiguration configuration) =>
        CreateClient(SitecoreConnectionResolver.FromConfiguration(configuration), configuration);

    public static HttpClient CreateClient(SitecoreConnectionSettings settings, IConfiguration configuration)
    {
        var handler = new HttpClientHandler();

        if (!string.IsNullOrWhiteSpace(settings.XConnectCertBase64))
        {
            var pfxBytes = Convert.FromBase64String(settings.XConnectCertBase64);
            var cert = new X509Certificate2(pfxBytes, settings.XConnectCertPassword ?? string.Empty);
            handler.ClientCertificates.Add(cert);
        }
        else if (!string.IsNullOrWhiteSpace(settings.XConnectCertThumbprint))
        {
            var thumbprint = ExtractThumbprint(settings.XConnectCertThumbprint);
            var cert = FindCertificateByThumbprint(thumbprint);
            if (cert is not null)
            {
                handler.ClientCertificates.Add(cert);
            }
        }

        if (bool.TryParse(configuration["Sitecore:AllowInvalidXConnectServerCert"], out var allowInvalid) && allowInvalid)
        {
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        }

        var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    public static string ExtractThumbprint(string value)
    {
        // Supports either raw thumbprint or Sitecore connection string format:
        // "StoreName=My;StoreLocation=LocalMachine;FindType=FindByThumbprint;FindValue=0266DBC5..."
        foreach (var part in value.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0].Trim().Equals("FindValue", StringComparison.OrdinalIgnoreCase))
            {
                return kv[1].Trim().Replace(" ", string.Empty);
            }
        }
        return value.Trim().Replace(" ", string.Empty);
    }

    private static X509Certificate2? FindCertificateByThumbprint(string thumbprint)
    {
        foreach (var location in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
        {
            using var store = new X509Store(StoreName.My, location);
            store.Open(OpenFlags.ReadOnly);
            var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
            if (matches.Count > 0)
            {
                return matches[0];
            }
        }
        return null;
    }

    private static bool IsInternalSitecoreUrl(string url)
    {
        var path = url.Trim().ToLowerInvariant();
        return path.StartsWith("/sitecore/")
            || path.StartsWith("/api/sitecore/")
            || path.StartsWith("/sitecore/api/")
            || path.StartsWith("/layouts/")
            || path.StartsWith("/sitecore modules/")
            || path.StartsWith("/fieldtracking/")
            || path.StartsWith("/formbuilder")
            || path.Contains("fxb.formitemid=");
    }
}
