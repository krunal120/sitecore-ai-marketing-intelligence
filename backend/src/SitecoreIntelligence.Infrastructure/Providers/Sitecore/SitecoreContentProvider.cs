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
                    HasSeoMetadata: m.HasSeoMetadata
                );
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to query Sitecore Master/Web databases.");
            return Array.Empty<ContentItemSummaryDto>();
        }
    }

    private static async Task<List<(Guid Id, string Name, string FullPath, string TemplateName, DateTime Updated, bool HasSeoMetadata)>> ReadItemsAsync(
        string cs, CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        const string sql = """
            WITH Pages AS (
                -- Level 1: children of /sitecore/content (e.g. AACN Web, Home)
                SELECT i.ID, i.Name, i.TemplateID, i.Updated,
                       CAST('/sitecore/content/' + i.Name AS nvarchar(1000)) AS FullPath
                FROM dbo.Items i
                WHERE i.ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450'
                  AND LEFT(i.Name, 2) <> '__'
                UNION ALL
                -- Level 2: site pages under Level 1 (e.g. /sitecore/content/AACN Web/Home, /Blogs)
                SELECT c.ID, c.Name, c.TemplateID, c.Updated,
                       CAST(p.FullPath + '/' + c.Name AS nvarchar(1000)) AS FullPath
                FROM dbo.Items c
                INNER JOIN (
                    SELECT ID, CAST('/sitecore/content/' + Name AS nvarchar(1000)) AS FullPath
                    FROM dbo.Items
                    WHERE ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450' AND LEFT(Name, 2) <> '__'
                ) p ON c.ParentID = p.ID
                WHERE LEFT(c.Name, 2) <> '__'
                UNION ALL
                -- Level 3: sub-pages under Level 2
                SELECT g.ID, g.Name, g.TemplateID, g.Updated,
                       CAST(p2.FullPath + '/' + g.Name AS nvarchar(1000)) AS FullPath
                FROM dbo.Items g
                INNER JOIN (
                    SELECT c.ID, CAST('/sitecore/content/' + s.Name + '/' + c.Name AS nvarchar(1000)) AS FullPath
                    FROM dbo.Items c
                    INNER JOIN dbo.Items s ON c.ParentID = s.ID
                    WHERE s.ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450' AND LEFT(c.Name, 2) <> '__'
                ) p2 ON g.ParentID = p2.ID
                WHERE LEFT(g.Name, 2) <> '__'
            )
            SELECT TOP (50)
                   pg.ID,
                   pg.Name,
                   pg.FullPath,
                   ISNULL(t.Name, CAST(pg.TemplateID AS nvarchar(36))) AS TemplateName,
                   pg.Updated,
                   CAST(0 AS bit) AS HasSeoMetadata
            FROM Pages pg
            LEFT JOIN dbo.Items t ON pg.TemplateID = t.ID
            WHERE pg.Name <> '*'
              AND LEN(pg.Name) > 1
              AND ISNULL(t.Name, '') NOT IN ('Folder', 'Node', 'Main section', 'Dictionary folder', 'Dictionary entry', 'Media folder')
              AND ISNULL(t.Name, '') NOT LIKE '%Answer%'
              AND ISNULL(t.Name, '') NOT LIKE '%Question%'
              AND ISNULL(t.Name, '') NOT LIKE '%Datasource%'
              AND ISNULL(t.Name, '') NOT LIKE '%Settings%'
            ORDER BY pg.Updated DESC;
            """;

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        var list = new List<(Guid Id, string Name, string FullPath, string TemplateName, DateTime Updated, bool HasSeoMetadata)>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                reader.GetGuid(0),
                reader.IsDBNull(1) ? "(unnamed)" : reader.GetString(1),
                reader.IsDBNull(2) ? "/sitecore/content" : reader.GetString(2),
                reader.IsDBNull(3) ? "" : reader.GetString(3),
                reader.GetDateTime(4),
                !reader.IsDBNull(5) && reader.GetBoolean(5)
            ));
        }
        await reader.CloseAsync();

        if (list.Count > 0)
        {
            var idParams = list.Select((_, idx) => $"@id{idx}").ToList();
            var seoSql = $"""
                SELECT DISTINCT vf.ItemId
                FROM dbo.VersionedFields vf
                INNER JOIN dbo.Items fi ON vf.FieldId = fi.ID
                WHERE vf.ItemId IN ({string.Join(", ", idParams)})
                  AND vf.Value <> ''
                  AND (fi.Name LIKE '%Meta%' OR fi.Name LIKE '%Seo%' OR fi.Name LIKE '%Browser Title%');
                """;
            await using var seoCmd = new SqlCommand(seoSql, conn) { CommandTimeout = 10 };
            for (var idx = 0; idx < list.Count; idx++)
            {
                seoCmd.Parameters.AddWithValue($"@id{idx}", list[idx].Id);
            }
            var seoSet = new HashSet<Guid>();
            await using var seoReader = await seoCmd.ExecuteReaderAsync(ct);
            while (await seoReader.ReadAsync(ct))
            {
                seoSet.Add(seoReader.GetGuid(0));
            }
            for (var idx = 0; idx < list.Count; idx++)
            {
                if (seoSet.Contains(list[idx].Id))
                {
                    var item = list[idx];
                    list[idx] = (item.Id, item.Name, item.FullPath, item.TemplateName, item.Updated, true);
                }
            }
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
