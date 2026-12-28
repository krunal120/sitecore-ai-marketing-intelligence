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
    private readonly ISitecoreConnectionResolver? _connectionResolver;

    public string ProviderName => "SitecoreContentProvider (Read-Only Master/Web)";
    public bool IsMockData => false;

    public SitecoreContentProvider(
        IConfiguration configuration,
        ILogger<SitecoreContentProvider> logger,
        ISitecoreConnectionResolver? connectionResolver = null)
    {
        _configuration = configuration;
        _logger = logger;
        _connectionResolver = connectionResolver;
    }

    public async Task<IReadOnlyList<ContentItemSummaryDto>> GetContentSummaryAsync(Guid? instanceId = null, CancellationToken ct = default)
    {
        var settings = _connectionResolver is not null
            ? await _connectionResolver.ResolveAsync(instanceId, ct)
            : SitecoreConnectionResolver.FromConfiguration(_configuration);

        var masterCs = settings.MasterConnectionString;
        var webCs = settings.WebConnectionString;

        if (string.IsNullOrWhiteSpace(masterCs))
        {
            return Array.Empty<ContentItemSummaryDto>();
        }

        try
        {
            var contentRootPath = settings.ContentRootPath;
            var excludedNames = (settings.ExcludedItemNames ?? "Data")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var excludedTemplates = (settings.ExcludedTemplatePatterns
                ?? "Folder,Node,Main section,Dictionary folder,Dictionary entry,Media folder,%Answer%,%Question%,%Datasource%,%Settings%")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var masterItems = await ReadItemsAsync(masterCs, contentRootPath, excludedNames, excludedTemplates, ct);
            var itemIds = masterItems.Select(m => m.Id).ToList();
            var webUpdatedMap = (!string.IsNullOrWhiteSpace(webCs) && itemIds.Count > 0)
                ? await ReadItemUpdatedMapAsync(webCs, itemIds, ct)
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
        string cs,
        string? contentRootPath,
        string[] excludedNames,
        string[] excludedTemplates,
        CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        var rootSegments = ParseContentSegments(contentRootPath);
        string homeRootCte;
        var parameters = new List<SqlParameter>();

        if (rootSegments.Length > 0)
        {
            // Walk exact path segments under /sitecore/content (0DE95AE4-41AB-4D01-9EB0-67441B7C2450)
            var cteParts = new List<string>
            {
                "Seg0 AS (SELECT ID, Name, TemplateID, Updated, CAST('/sitecore/content/' + Name AS nvarchar(1000)) AS FullPath FROM dbo.Items WHERE ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450' AND LOWER(Name) = LOWER(@seg0))"
            };
            parameters.Add(new SqlParameter("@seg0", rootSegments[0]));

            for (var i = 1; i < rootSegments.Length; i++)
            {
                cteParts.Add(
                    $"Seg{i} AS (SELECT c.ID, c.Name, c.TemplateID, c.Updated, CAST(p.FullPath + '/' + c.Name AS nvarchar(1000)) AS FullPath FROM dbo.Items c INNER JOIN Seg{i - 1} p ON c.ParentID = p.ID WHERE LOWER(c.Name) = LOWER(@seg{i}))");
                parameters.Add(new SqlParameter($"@seg{i}", rootSegments[i]));
            }

            homeRootCte = string.Join(",\n", cteParts) + $",\nHomeRoot AS (SELECT ID, Name, TemplateID, Updated, FullPath, 0 AS Depth FROM Seg{rootSegments.Length - 1})";
        }
        else
        {
            // Auto-discover /sitecore/content/Home (classic) or /sitecore/content/<Site>/Home (SXA / multi-site)
            homeRootCte = """
                HomeRoot AS (
                    SELECT h.ID, h.Name, h.TemplateID, h.Updated,
                           CAST('/sitecore/content/' + h.Name AS nvarchar(1000)) AS FullPath,
                           0 AS Depth
                    FROM dbo.Items h
                    WHERE h.ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450'
                      AND LOWER(h.Name) = 'home'
                    UNION ALL
                    SELECT h.ID, h.Name, h.TemplateID, h.Updated,
                           CAST('/sitecore/content/' + s.Name + '/' + h.Name AS nvarchar(1000)) AS FullPath,
                           0 AS Depth
                    FROM dbo.Items h
                    INNER JOIN dbo.Items s ON h.ParentID = s.ID
                    WHERE s.ParentID = '0DE95AE4-41AB-4D01-9EB0-67441B7C2450'
                      AND LOWER(h.Name) = 'home'
                )
                """;
        }

        var filterClauses = new List<string> { "pg.Name <> '*'", "LEN(pg.Name) > 1" };
        for (var i = 0; i < excludedNames.Length; i++)
        {
            filterClauses.Add($"pg.Name <> @exName{i}");
            parameters.Add(new SqlParameter($"@exName{i}", excludedNames[i]));
        }
        for (var i = 0; i < excludedTemplates.Length; i++)
        {
            var pattern = excludedTemplates[i];
            if (pattern.Contains('%'))
            {
                filterClauses.Add($"ISNULL(t.Name, '') NOT LIKE @exTpl{i}");
            }
            else
            {
                filterClauses.Add($"ISNULL(t.Name, '') <> @exTpl{i}");
            }
            parameters.Add(new SqlParameter($"@exTpl{i}", pattern));
        }

        var sql = $"""
            WITH {homeRootCte},
            Pages AS (
                SELECT ID, Name, TemplateID, Updated, FullPath, Depth FROM HomeRoot
                UNION ALL
                SELECT c.ID, c.Name, c.TemplateID, c.Updated,
                       CAST(p.FullPath + '/' + c.Name AS nvarchar(1000)) AS FullPath,
                       p.Depth + 1 AS Depth
                FROM dbo.Items c
                INNER JOIN Pages p ON c.ParentID = p.ID
                WHERE p.Depth < 3
                  AND LEFT(c.Name, 2) <> '__'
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
            WHERE {string.Join(" AND ", filterClauses)}
            ORDER BY pg.Updated DESC;
            """;

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 15 };
        cmd.Parameters.AddRange(parameters.ToArray());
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
            var idInClause = string.Join(", ", idParams);

            var seoSql = $"""
                SELECT DISTINCT vf.ItemId
                FROM dbo.VersionedFields vf
                INNER JOIN dbo.Items fi ON vf.FieldId = fi.ID
                WHERE vf.ItemId IN ({idInClause})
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
            await seoReader.CloseAsync();

            var maxUpdatedMap = await QueryLatestFieldUpdatedAsync(conn, list.Select(x => x.Id).ToList(), ct);

            for (var idx = 0; idx < list.Count; idx++)
            {
                var item = list[idx];
                var latest = maxUpdatedMap.TryGetValue(item.Id, out var fieldMax) && fieldMax > item.Updated
                    ? fieldMax
                    : item.Updated;
                var hasSeo = seoSet.Contains(item.Id);
                list[idx] = (item.Id, item.Name, item.FullPath, item.TemplateName, latest, hasSeo);
            }
        }

        return list;
    }

    private static async Task<Dictionary<Guid, DateTime>> ReadItemUpdatedMapAsync(
        string cs,
        IReadOnlyList<Guid> itemIds,
        CancellationToken ct)
    {
        var builder = new SqlConnectionStringBuilder(cs) { ApplicationIntent = ApplicationIntent.ReadOnly };
        await using var conn = new SqlConnection(builder.ConnectionString);
        await conn.OpenAsync(ct);

        var idParams = itemIds.Select((_, i) => $"@id{i}").ToList();
        var sql = $"SELECT ID, Updated FROM dbo.Items WHERE ID IN ({string.Join(", ", idParams)});";
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 10 };
        for (var i = 0; i < itemIds.Count; i++)
        {
            cmd.Parameters.AddWithValue($"@id{i}", itemIds[i]);
        }

        var map = new Dictionary<Guid, DateTime>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            map[reader.GetGuid(0)] = reader.GetDateTime(1);
        }
        await reader.CloseAsync();

        var fieldMaxMap = await QueryLatestFieldUpdatedAsync(conn, itemIds, ct);
        foreach (var kv in fieldMaxMap)
        {
            if (!map.TryGetValue(kv.Key, out var existing) || kv.Value > existing)
            {
                map[kv.Key] = kv.Value;
            }
        }

        return map;
    }

    private static async Task<Dictionary<Guid, DateTime>> QueryLatestFieldUpdatedAsync(
        SqlConnection conn,
        IReadOnlyList<Guid> itemIds,
        CancellationToken ct)
    {
        var idParams = itemIds.Select((_, i) => $"@f{i}").ToList();
        var inClause = string.Join(", ", idParams);
        var sql = $"""
            SELECT ItemId, MAX(Updated) AS MaxUpdated
            FROM (
                SELECT ItemId, Updated FROM dbo.VersionedFields WHERE ItemId IN ({inClause})
                UNION ALL
                SELECT ItemId, Updated FROM dbo.SharedFields WHERE ItemId IN ({inClause})
                UNION ALL
                SELECT ItemId, Updated FROM dbo.UnversionedFields WHERE ItemId IN ({inClause})
            ) f
            GROUP BY ItemId;
            """;

        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 10 };
        for (var i = 0; i < itemIds.Count; i++)
        {
            cmd.Parameters.AddWithValue($"@f{i}", itemIds[i]);
        }

        var map = new Dictionary<Guid, DateTime>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(1))
            {
                map[reader.GetGuid(0)] = reader.GetDateTime(1);
            }
        }
        return map;
    }

    private static string[] ParseContentSegments(string? contentRootPath)
    {
        if (string.IsNullOrWhiteSpace(contentRootPath))
        {
            return Array.Empty<string>();
        }

        var trimmed = contentRootPath.Trim().Trim('/');
        if (trimmed.StartsWith("sitecore/content", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["sitecore/content".Length..].Trim('/');
        }

        return string.IsNullOrWhiteSpace(trimmed)
            ? Array.Empty<string>()
            : trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
