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
                    Path: m.FullPath,
                    TemplateName: m.TemplateName,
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

    private static async Task<List<(Guid Id, string Name, string FullPath, string TemplateName, DateTime Updated)>> ReadItemsAsync(
        string cs, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        const string sql = """
            WITH ContentTree AS (
                SELECT ID, Name, TemplateID, Updated,
                       CAST('/sitecore/' + Name AS nvarchar(1000)) AS FullPath,
                       0 AS Depth
                FROM dbo.Items
                WHERE ID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450'
                UNION ALL
                SELECT c.ID, c.Name, c.TemplateID, c.Updated,
                       CAST(p.FullPath + '/' + c.Name AS nvarchar(1000)) AS FullPath,
                       p.Depth + 1 AS Depth
                FROM dbo.Items c
                INNER JOIN ContentTree p ON c.ParentID = p.ID
                WHERE p.Depth < 6
                  AND c.Name NOT LIKE '__%'
            )
            SELECT TOP (50)
                   ct.ID,
                   ct.Name,
                   ct.FullPath,
                   ISNULL(t.Name, CAST(ct.TemplateID AS nvarchar(36))) AS TemplateName,
                   ct.Updated
            FROM ContentTree ct
            LEFT JOIN dbo.Items t ON ct.TemplateID = t.ID
            WHERE ct.Depth >= 2
              AND ct.Name <> '*'
              AND ISNULL(t.Name, '') NOT IN ('Folder', 'Node', 'Main section')
            ORDER BY ct.Updated DESC;
            """;

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        var list = new List<(Guid, string, string, string, DateTime)>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                reader.GetGuid(0),
                reader.IsDBNull(1) ? "(unnamed)" : reader.GetString(1),
                reader.IsDBNull(2) ? "/sitecore/content" : reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3),
                reader.GetDateTime(4)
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
