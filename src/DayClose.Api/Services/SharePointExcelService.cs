using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClosedXML.Excel;
using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class SharePointExcelService(
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    AppDbContext db,
    ILogger<SharePointExcelService> log)
{
    const string DefaultDownloadUrl =
        "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM?download=1";

    public async Task<byte[]> DownloadWorkbookAsync(CancellationToken ct)
    {
        var url = config["DAYCLOSE_SHAREPOINT_DOWNLOAD_URL"] ?? DefaultDownloadUrl;
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (compatible; DayClose/1.0)");
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        if (bytes.Length < 4 || bytes[0] != 0x50 || bytes[1] != 0x4B)
        {
            throw new InvalidOperationException(
                "SharePoint não devolveu um Excel (.xlsx). Confira DAYCLOSE_SHAREPOINT_DOWNLOAD_URL ou se o link exige login.");
        }
        return bytes;
    }

    public async Task<int> ImportMonthAsync(string yearMonth, CancellationToken ct)
    {
        var bytes = await DownloadWorkbookAsync(ct);
        await using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        if (!wb.Worksheets.TryGetWorksheet(yearMonth, out var ws))
            throw new InvalidOperationException($"Aba {yearMonth} não encontrada na planilha.");

        var yellowXfs = LoadYellowStyleIndices(bytes);
        var yellowRows = LoadYellowRowsInColumnP(bytes, yearMonth, yellowXfs);
        var updated = 0;

        for (var day = 1; day <= 31; day++)
        {
            var workDate = ParseMonthDay(yearMonth, day);
            if (workDate is null)
                continue;
            var row = 6 + day;
            var pCell = ws.Cell(row, "P");
            if (pCell.IsEmpty())
                continue;
            var frac = pCell.GetDouble();
            if (frac <= 0)
                continue;
            var hours = (decimal)(frac * 24);
            var isYellow = yellowRows.Contains(row) || IsYellowCell(pCell, yellowXfs);

            var ids = new List<int>();
            foreach (var col in new[] { "V", "W", "X", "Y", "Z", "AA" })
            {
                var v = ws.Cell(row, col).GetString();
                ids.AddRange(TimeHelpers.ParseWiIds(v));
            }
            ids = ids.Distinct().ToList();

            var dayEntity = await db.WorkDays.FirstOrDefaultAsync(d => d.WorkDate == workDate.Value, ct);
            if (dayEntity is null)
            {
                dayEntity = new WorkDay { WorkDate = workDate.Value };
                db.WorkDays.Add(dayEntity);
            }
            dayEntity.SharePointHours = hours;
            dayEntity.SharePointDoubled = isYellow;
            dayEntity.SharePointIds = ids.Count > 0 ? string.Join(", ", ids) : null;
            dayEntity.UpdatedAt = DateTimeOffset.UtcNow;
            updated++;
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("SharePoint import {Month}: {Count} dias", yearMonth, updated);
        return updated;
    }

    static DateOnly? ParseMonthDay(string yearMonth, int day)
    {
        if (!DateOnly.TryParse($"{yearMonth}-{day:D2}", out var d))
            return null;
        if (d.Day != day)
            return null;
        return d;
    }

    static bool IsYellowCell(IXLCell cell, HashSet<int> yellowXfs) => false;

    static HashSet<int> LoadYellowRowsInColumnP(byte[] xlsxBytes, string sheetName, HashSet<int> yellowXfs)
    {
        var rows = new HashSet<int>();
        if (yellowXfs.Count == 0)
            return rows;
        try
        {
            using var zip = new ZipArchive(new MemoryStream(xlsxBytes), ZipArchiveMode.Read);
            var workbookEntry = zip.GetEntry("xl/workbook.xml");
            var relsEntry = zip.GetEntry("xl/_rels/workbook.xml.rels");
            if (workbookEntry is null || relsEntry is null)
                return rows;
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace relNs = "http://schemas.openxmlformats.org/package/2006/relationships";
            var wb = XDocument.Load(workbookEntry.Open());
            var rels = XDocument.Load(relsEntry.Open());
            var sheet = wb.Root?.Element(ns + "sheets")?.Elements(ns + "sheet")
                .FirstOrDefault(s => (string?)s.Attribute("name") == sheetName);
            var rId = sheet?.Attribute(XNamespace.Get("http://schemas.openxmlformats.org/officeDocument/2006/relationships") + "id")?.Value;
            if (rId is null)
                return rows;
            var target = rels.Root?.Elements(relNs + "Relationship")
                .FirstOrDefault(r => (string?)r.Attribute("Id") == rId)
                ?.Attribute("Target")?.Value;
            if (target is null)
                return rows;
            var sheetPath = target.StartsWith('/') ? target[1..] : "xl/" + target.TrimStart('/');
            var sheetEntry = zip.GetEntry(sheetPath);
            if (sheetEntry is null)
                return rows;
            var sh = XDocument.Load(sheetEntry.Open());
            foreach (var row in sh.Root?.Element(ns + "sheetData")?.Elements(ns + "row") ?? [])
            {
                if (!int.TryParse(row.Attribute("r")?.Value, out var rowNum) || rowNum is < 7 or > 37)
                    continue;
                var pCell = row.Elements(ns + "c").FirstOrDefault(c =>
                    string.Equals(c.Attribute("r")?.Value, $"P{rowNum}", StringComparison.OrdinalIgnoreCase));
                if (pCell is null)
                    continue;
                if (int.TryParse(pCell.Attribute("s")?.Value, out var xf) && yellowXfs.Contains(xf))
                    rows.Add(rowNum);
            }
        }
        catch
        {
            // optional
        }
        return rows;
    }

    /// <summary>Parse xl/styles.xml como na skill NF (fill FFFFFF00).</summary>
    public static HashSet<int> LoadYellowStyleIndices(byte[] xlsxBytes)
    {
        var result = new HashSet<int>();
        try
        {
            using var zip = new ZipArchive(new MemoryStream(xlsxBytes), ZipArchiveMode.Read);
            var entry = zip.GetEntry("xl/styles.xml");
            if (entry is null)
                return result;
            using var stream = entry.Open();
            var doc = XDocument.Load(stream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var fills = doc.Root?.Element(ns + "fills")?.Elements(ns + "fill").ToList() ?? [];
            var yellowFillIds = new HashSet<int>();
            for (var i = 0; i < fills.Count; i++)
            {
                var fg = fills[i].Descendants(ns + "fgColor").FirstOrDefault();
                var rgb = fg?.Attribute("rgb")?.Value ?? "";
                if (rgb.Equals("FFFFFF00", StringComparison.OrdinalIgnoreCase))
                    yellowFillIds.Add(i);
            }
            var xfs = doc.Root?.Element(ns + "cellXfs")?.Elements(ns + "xf").ToList() ?? [];
            for (var j = 0; j < xfs.Count; j++)
            {
                if (int.TryParse(xfs[j].Attribute("fillId")?.Value, out var fillId) && yellowFillIds.Contains(fillId))
                    result.Add(j);
            }
        }
        catch
        {
            // optional
        }
        return result;
    }

    public async Task PushDayToSharePointAsync(DateOnly workDate, CancellationToken ct)
    {
        // Push exige Microsoft Graph (device flow) — fase 2; por ora só import.
        await Task.CompletedTask;
        throw new NotImplementedException(
            "Envio ao SharePoint via Graph ainda não migrado para .NET. Use o app legado ou importe do Excel.");
    }
}