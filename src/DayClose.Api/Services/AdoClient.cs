using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class AdoClient(
    IConfiguration config,
    IHttpClientFactory httpClientFactory,
    AppDbContext db,
    ILogger<AdoClient> log)
{
    const string Org = "inpart";
    const string ProjectId = "f98db549-556c-46f6-be5e-f36cd4954153";
    const string ProjectName = "Inpart Saúde Projetos";
    const string UserDisplay = "Italo Maranhão";

    string BaseUrl => $"https://dev.azure.com/{Org}/{ProjectId}";

    public bool IsConfigured =>
        !string.IsNullOrEmpty(config["AZURE_DEVOPS_PAT_INPART"] ??
                              Environment.GetEnvironmentVariable("AZURE_DEVOPS_PAT_INPART"));

    HttpClient? TryCreateClient()
    {
        var pat = config["AZURE_DEVOPS_PAT_INPART"] ?? Environment.GetEnvironmentVariable("AZURE_DEVOPS_PAT_INPART");
        if (string.IsNullOrEmpty(pat))
            return null;
        var client = httpClientFactory.CreateClient("ado");
        var b64 = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{pat}"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", b64);
        return client;
    }

    HttpClient CreateClient() =>
        TryCreateClient() ?? throw new InvalidOperationException("AZURE_DEVOPS_PAT_INPART não definido");

    public async Task<Dictionary<string, int>> PollClosedAsync(CancellationToken ct)
    {
        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var since = settings.LastAdoPollUtc;
        if (string.IsNullOrEmpty(since))
            since = DateTime.UtcNow.AddDays(-14).ToString("O");

        var wiql = $"""
            SELECT [System.Id]
            FROM WorkItems
            WHERE [System.TeamProject] = '{ProjectName}'
              AND [System.WorkItemType] IN ('Task', 'Bug')
              AND [System.State] = 'Closed'
              AND [System.ChangedBy] = '{UserDisplay}'
              AND [Microsoft.VSTS.Common.ClosedDate] >= '{since[..10]}'
            ORDER BY [Microsoft.VSTS.Common.ClosedDate] DESC
            """;

        using var client = CreateClient();
        var ids = await WiqlIdsAsync(client, wiql, ct);
        string? newest = null;
        var added = 0;
        var skipped = 0;

        foreach (var chunk in ids.Chunk(200))
        {
            var batch = new
            {
                ids = chunk,
                fields = new[]
                {
                    "System.Id", "System.Title", "System.WorkItemType", "System.ChangedBy",
                    "Microsoft.VSTS.Common.ClosedDate",
                    "Microsoft.VSTS.Scheduling.CompletedWork",
                    "Microsoft.VSTS.Scheduling.OriginalEstimate",
                },
            };
            var json = JsonSerializer.Serialize(batch);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await client.PostAsync($"{BaseUrl}/_apis/wit/workitemsbatch?api-version=7.1", content, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            foreach (var wi in doc.RootElement.GetProperty("value").EnumerateArray())
            {
                var fields = wi.GetProperty("fields");
                var wiId = fields.GetProperty("System.Id").GetInt32();
                var changed = fields.TryGetProperty("System.ChangedBy", out var cb)
                    ? cb.GetProperty("displayName").GetString()
                    : null;
                if (changed != UserDisplay)
                {
                    skipped++;
                    continue;
                }
                if (!fields.TryGetProperty("Microsoft.VSTS.Common.ClosedDate", out var closedEl))
                {
                    skipped++;
                    continue;
                }
                var closedAt = closedEl.GetString()!;
                if (newest is null || string.CompareOrdinal(closedAt, newest) > 0)
                    newest = closedAt;

                var workDate = TimeHelpers.ClosedAtToLocalDate(closedAt);
                var workbookId = await SharePointWorkbookSeed.DefaultWorkbookIdAsync(db, ct);
                var day = await db.WorkDays.Include(d => d.ClosedItems)
                    .FirstOrDefaultAsync(d => d.SharePointWorkbookId == workbookId && d.WorkDate == workDate, ct);
                if (day is null)
                {
                    day = new WorkDay { WorkDate = workDate, SharePointWorkbookId = workbookId };
                    db.WorkDays.Add(day);
                    await db.SaveChangesAsync(ct);
                }

                var title = fields.TryGetProperty("System.Title", out var t) ? t.GetString() ?? "" : "";
                var existing = day.ClosedItems.FirstOrDefault(c => c.WiId == wiId);
                if (existing is null)
                {
                    existing = new ClosedWorkItem { WorkDayId = day.Id, WiId = wiId };
                    day.ClosedItems.Add(existing);
                }
                existing.Title = title;
                existing.WorkItemType = fields.TryGetProperty("System.WorkItemType", out var wt)
                    ? wt.GetString() ?? ""
                    : "";
                existing.CompletedWork = fields.TryGetProperty("Microsoft.VSTS.Scheduling.CompletedWork", out var cw)
                    ? (decimal?)cw.GetDecimal()
                    : null;
                existing.OriginalEstimate = fields.TryGetProperty("Microsoft.VSTS.Scheduling.OriginalEstimate", out var oe)
                    ? (decimal?)oe.GetDecimal()
                    : null;
                existing.ClosedAt = DateTimeOffset.Parse(closedAt, CultureInfo.InvariantCulture);
                existing.IsEstimativa = title.Contains("estimativa", StringComparison.OrdinalIgnoreCase);
                added++;
            }
        }

        var row = await db.Settings.FirstAsync(ct);
        if (newest is not null)
            row.LastAdoPollUtc = newest;
        await db.SaveChangesAsync(ct);
        log.LogInformation("ADO poll added={Added} skipped={Skipped}", added, skipped);
        return new Dictionary<string, int>
        {
            ["added"] = added,
            ["skipped"] = skipped,
            ["candidates"] = ids.Count,
        };
    }

    async Task<List<int>> WiqlIdsAsync(HttpClient client, string wiql, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(new { query = wiql });
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        var resp = await client.PostAsync($"{BaseUrl}/_apis/wit/wiql?api-version=7.1", content, ct);
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var list = new List<int>();
        if (doc.RootElement.TryGetProperty("workItems", out var wis))
        {
            foreach (var w in wis.EnumerateArray())
                list.Add(w.GetProperty("id").GetInt32());
        }
        return list;
    }

    public async Task<Dictionary<int, PaymentCalculator.WiMeta>> FetchMetaForIdsAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        var meta = new Dictionary<int, PaymentCalculator.WiMeta>();
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
            return meta;
        var client = TryCreateClient();
        if (client is null)
            return meta;
        using (client)
        {
            return await FetchMetaForIdsInternalAsync(client, idList, ct);
        }
    }

    async Task<Dictionary<int, PaymentCalculator.WiMeta>> FetchMetaForIdsInternalAsync(
        HttpClient client,
        List<int> idList,
        CancellationToken ct)
    {
        var meta = new Dictionary<int, PaymentCalculator.WiMeta>();

        async Task BatchFetchAsync(IEnumerable<int> chunk)
        {
            var batch = new
            {
                ids = chunk,
                fields = new[] { "System.Id", "System.WorkItemType", "System.Title", "System.Parent", "System.CreatedDate" },
            };
            var json = JsonSerializer.Serialize(batch);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            var resp = await client.PostAsync($"{BaseUrl}/_apis/wit/workitemsbatch?api-version=7.1", content, ct);
            resp.EnsureSuccessStatusCode();
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            foreach (var wi in doc.RootElement.GetProperty("value").EnumerateArray())
            {
                var fields = wi.GetProperty("fields");
                var id = fields.GetProperty("System.Id").GetInt32();
                DateTimeOffset? created = null;
                if (fields.TryGetProperty("System.CreatedDate", out var cd))
                    created = DateTimeOffset.Parse(cd.GetString()!, CultureInfo.InvariantCulture);
                int? parent = ReadParentId(fields);
                meta[id] = new PaymentCalculator.WiMeta(
                    fields.TryGetProperty("System.WorkItemType", out var wt) ? wt.GetString() ?? "" : "",
                    fields.TryGetProperty("System.Title", out var ti) ? ti.GetString() : null,
                    parent,
                    created);
            }
        }

        foreach (var chunk in idList.Chunk(200))
            await BatchFetchAsync(chunk);

        var toFetch = new HashSet<int>(meta.Values.Where(m => m.Parent is int p).Select(m => m.Parent!.Value));
        for (var hop = 0; hop < 5; hop++)
        {
            var need = toFetch.Where(id => !meta.ContainsKey(id)).ToList();
            if (need.Count == 0)
                break;
            foreach (var chunk in need.Chunk(200))
                await BatchFetchAsync(chunk);
            foreach (var m in meta.Values)
                if (m.Parent is int p)
                    toFetch.Add(p);
        }

        return meta;
    }

    static int? ReadParentId(JsonElement fields)
    {
        if (!fields.TryGetProperty("System.Parent", out var p))
            return null;
        return p.ValueKind switch
        {
            JsonValueKind.Number => p.TryGetInt32(out var n) ? n : null,
            JsonValueKind.String => int.TryParse(p.GetString(), out var s) ? s : null,
            _ => null,
        };
    }
}