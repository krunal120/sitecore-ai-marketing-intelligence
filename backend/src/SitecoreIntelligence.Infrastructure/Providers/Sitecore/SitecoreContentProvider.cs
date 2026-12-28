using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SitecoreIntelligence.Application.Interfaces;

namespace SitecoreIntelligence.Infrastructure.Providers.Sitecore;

/// <summary>
/// Strictly READ-ONLY Sitecore Master & Web database content provider.
/// Queries dbo.Items (ID, Name, TemplateID, Updated) to compare authored vs. published items.
/// </summary>
public class SitecoreContentProvider : ISitecoreContentProvider
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<SitecoreContentProvider> _logger;

    public string ProviderName => "SitecoreContentProvider (Read-Only Master/Web)";
    public bool IsMockData => false;

    public SitecoreContentProvider(IConfiguration configuration, ILogger<SitecoreContentProvider> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ContentItemSummaryDto>> GetContentSummaryAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        var masterCs = _configuration["Sitecore:MasterConnectionString"];
        var webCs = _configuration["Sitecore:WebConnectionString"];

        if (string.IsNullOrWhiteSpace(masterCs))
        {
            return Array.Empty<ContentItemSummaryDto>();
        }

        try
        {
            var masterItems = await ReadItemsAsync(masterCs, ct);
            var webUpdatedMap = !string.IsNullOrWhiteSpace(webCs)
                ? await ReadItemUpdatedMapAsync(webCs, ct)
                : new Dictionary<Guid, DateTime>();

            return masterItems.Select(m =>
            {
                var isPublished = webUpdatedMap.TryGetValue(m.Id, out var webUpdated);
                var hasUnpublishedChanges = isPublished && m.Updated > webUpdated.AddSeconds(1);
                return new ContentItemSummaryDto(
                    ItemId: m.Id.ToString("B").ToUpperInvariant(),
                    Name: m.Name,
                    Path: $"/sitecore/content/{m.Name}",
                    TemplateName: m.TemplateId.ToString("B").ToUpperInvariant(),
                    IsPublishedToWeb: isPublished,
                    HasUnpublishedChanges: hasUnpublishedChanges,
                    HasSeoMetadata: true
                );
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore Master/Web databases.");
            return Array.Empty<ContentItemSummaryDto>();
        }
    }

    private static async Task<List<(Guid Id, string Name, Guid TemplateId, DateTime Updated)>> ReadItemsAsync(
        string cs, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        const string sql = """
            SELECT TOP (50) ID, Name, TemplateID, Updated
            FROM dbo.Items
            WHERE Name NOT LIKE '__%'
            ORDER BY Updated DESC;
            """;

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        var list = new List<(Guid, string, Guid, DateTime)>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                reader.GetGuid(0),
                reader.IsDBNull(1) ? "(unnamed)" : reader.GetString(1),
                reader.GetGuid(2),
                reader.GetDateTime(3)
            ));
        }
        return list;
    }

    private static async Task<Dictionary<Guid, DateTime>> ReadItemUpdatedMapAsync(string cs, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        const string sql = "SELECT ID, Updated FROM dbo.Items;";
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        var map = new Dictionary<Guid, DateTime>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            map[reader.GetGuid(0)] = reader.GetDateTime(1);
        }
        return map;
    }
}
