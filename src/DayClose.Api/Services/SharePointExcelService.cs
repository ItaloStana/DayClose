using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using ClosedXML.Excel;
using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public record SharePointPushResult(
    string WorkDate,
    int Row,
    string Sheet,
    decimal? PunchHours,
    string Project,
    IReadOnlyList<int> Ids);

public class SharePointExcelService(
    IHttpClientFactory httpClientFactory,
    IConfiguration config,
    AppDbContext db,
    MicrosoftGraphAuthService graphAuth,
    ILogger<SharePointExcelService> log)
{
    const string DefaultDownloadUrl =
        "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM?download=1";

    const string DefaultShareUrl =
        "https://zdzcodecombr-my.sharepoint.com/:x:/g/personal/zdzislaw_zdzcode_com_br/IQBeTeBCYWhTQ5NR4PUOJyX1AXSocq3NoYyFKt2iijYo_VM";

    public async Task<byte[]> DownloadWorkbookAsync(SharePointWorkbook source, CancellationToken ct)
    {
        var url = string.IsNullOrWhiteSpace(source.DownloadUrl)
            ? config["DAYCLOSE_SHAREPOINT_DOWNLOAD_URL"] ?? DefaultDownloadUrl
            : source.DownloadUrl;
        return await DownloadBytesFromUrlAsync(url, ct);
    }

    public async Task<List<string>> ListMonthSheetsAsync(SharePointWorkbook source, CancellationToken ct)
    {
        var bytes = await DownloadWorkbookAsync(source, ct);
        await using var ms = new MemoryStream(bytes);
        using var wb = new XLWorkbook(ms);
        return wb.Worksheets
            .Select(ws => ws.Name)
            .Where(SharePointUrlHelper.IsMonthSheet)
            .OrderByDescending(x => x)
            .ToList();
    }

    async Task<byte[]> DownloadBytesFromUrlAsync(string url, CancellationToken ct)
    {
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
                "SharePoint não devolveu um Excel (.xlsx). Use link público de download ou confira o link salvo.");
        }
        return bytes;
    }

    public async Task<int> ImportMonthAsync(SharePointWorkbook source, string yearMonth, CancellationToken ct)
    {
        var bytes = await DownloadWorkbookAsync(source, ct);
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
            TryReadHoursFromTotalCell(pCell, out var hours);
            var start = TryReadClockCell(ws.Cell(row, "E"));
            var lunchOut = TryReadClockCell(ws.Cell(row, "F"));
            var lunchIn = TryReadClockCell(ws.Cell(row, "G"));
            var end = TryReadClockCell(ws.Cell(row, "H"));

            var ids = new List<int>();
            foreach (var col in new[] { "V", "W", "X", "Y", "Z", "AA" })
            {
                var v = ReadCellText(ws.Cell(row, col));
                ids.AddRange(TimeHelpers.ParseWiIds(v));
            }
            ids = ids.Distinct().ToList();

            var hasPunch = start is not null || lunchOut is not null || lunchIn is not null || end is not null;
            if (hours <= 0 && !hasPunch && ids.Count == 0)
                continue;

            if (hours <= 0 && hasPunch)
            {
                var computed = TimeHelpers.PunchHours(start, end, 0, lunchOut, lunchIn);
                if (computed is decimal ch)
                    hours = ch;
            }

            var isYellow = (hours > 0 && (yellowRows.Contains(row) || IsYellowCell(pCell, yellowXfs)));

            var dayEntity = await db.WorkDays.Include(d => d.ClosedItems).FirstOrDefaultAsync(
                d => d.SharePointWorkbookId == source.Id && d.WorkDate == workDate.Value, ct);
            if (dayEntity is null)
            {
                dayEntity = new WorkDay { WorkDate = workDate.Value, SharePointWorkbookId = source.Id };
                db.WorkDays.Add(dayEntity);
            }

            if (start is not null) dayEntity.StartTime = start;
            if (lunchOut is not null) dayEntity.LunchOutTime = lunchOut;
            if (lunchIn is not null) dayEntity.LunchInTime = lunchIn;
            if (end is not null) dayEntity.EndTime = end;
            if (hours > 0)
            {
                dayEntity.SharePointHours = hours;
                dayEntity.SharePointDoubled = isYellow;
            }
            dayEntity.SharePointIds = ids.Count > 0 ? string.Join(", ", ids) : dayEntity.SharePointIds;
            SyncSharePointWorkItems(dayEntity, ids, workDate.Value);
            dayEntity.UpdatedAt = DateTimeOffset.UtcNow;
            updated++;
        }

        await db.SaveChangesAsync(ct);
        log.LogInformation("SharePoint import {Workbook} {Month}: {Count} dias", source.Title, yearMonth, updated);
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

    /// <summary>Lê coluna P (total): fração do dia, hora Excel ou texto.</summary>
    static bool TryReadHoursFromTotalCell(IXLCell cell, out decimal hours)
    {
        hours = 0;
        if (cell.IsEmpty())
            return false;
        try
        {
            if (cell.DataType == XLDataType.Number)
                return TryHoursFromDayFraction(Convert.ToDouble(cell.Value), out hours);
            if (cell.DataType == XLDataType.TimeSpan)
            {
                hours = Math.Round((decimal)cell.GetTimeSpan().TotalHours, 4);
                return hours > 0;
            }
            if (cell.DataType == XLDataType.DateTime)
            {
                var dt = cell.GetDateTime();
                hours = Math.Round((decimal)(dt.TimeOfDay.TotalHours), 4);
                if (hours > 0)
                    return true;
                return TryHoursFromDayFraction(dt.TimeOfDay.TotalSeconds / 86400.0, out hours);
            }
        }
        catch (InvalidCastException)
        {
            // fallback abaixo
        }

        if (cell.TryGetValue(out double d) && TryHoursFromDayFraction(d, out hours))
            return true;
        if (cell.TryGetValue(out TimeSpan ts))
        {
            hours = Math.Round((decimal)ts.TotalHours, 4);
            return hours > 0;
        }
        var text = ReadCellText(cell);
        if (string.IsNullOrWhiteSpace(text))
            return false;
        if (decimal.TryParse(text.Replace(',', '.'), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var direct))
        {
            if (direct is > 0 and <= 1)
            {
                hours = Math.Round(direct * 24m, 4);
                return hours > 0;
            }
            hours = Math.Round(direct, 4);
            return hours > 0;
        }
        if (TimeHelpers.TryParseHm(text, out var hm))
        {
            hours = Math.Round((decimal)hm.TotalHours, 4);
            return hours > 0;
        }
        return false;
    }

    static bool TryHoursFromDayFraction(double frac, out decimal hours)
    {
        hours = 0;
        if (double.IsNaN(frac) || double.IsInfinity(frac) || frac <= 0)
            return false;
        // Excel costuma guardar duração como fração do dia (ex.: 8h → 0,333…).
        if (frac > 0 && frac < 1.5)
            hours = Math.Round((decimal)(frac * 24.0), 4);
        else
            hours = Math.Round((decimal)frac, 4);
        return hours > 0;
    }

    static void SyncSharePointWorkItems(WorkDay day, List<int> ids, DateOnly workDate)
    {
        if (ids.Count == 0)
            return;
        var existing = day.ClosedItems.ToDictionary(c => c.WiId);
        var closedAt = new DateTimeOffset(workDate.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        foreach (var id in ids)
        {
            if (existing.ContainsKey(id))
                continue;
            day.ClosedItems.Add(new ClosedWorkItem
            {
                WiId = id,
                Title = $"#{id} (planilha)",
                WorkItemType = "SharePoint",
                ClosedAt = closedAt,
            });
        }
    }

    static string? TryReadClockCell(IXLCell cell)
    {
        if (cell.IsEmpty())
            return null;
        try
        {
            if (cell.DataType == XLDataType.DateTime)
                return TimeHelpers.FormatClock(cell.GetDateTime().TimeOfDay);
            if (cell.DataType == XLDataType.TimeSpan)
                return TimeHelpers.FormatClock(cell.GetTimeSpan());
            if (cell.DataType == XLDataType.Number)
            {
                var hm = TimeHelpers.ExcelFractionToClockHm(Convert.ToDouble(cell.Value));
                if (hm is not null)
                    return hm;
            }
        }
        catch (InvalidCastException)
        {
            // fallthrough
        }

        if (cell.TryGetValue(out double frac))
        {
            var hm = TimeHelpers.ExcelFractionToClockHm(frac);
            if (hm is not null)
                return hm;
        }
        var text = ReadCellText(cell);
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (TimeHelpers.TryParseHm(text, out var ts))
            return TimeHelpers.FormatClock(ts);
        return null;
    }

    static string ReadCellText(IXLCell cell)
    {
        if (cell.IsEmpty())
            return "";
        try
        {
            if (cell.DataType == XLDataType.Number)
                return cell.GetDouble().ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        catch
        {
            // texto abaixo
        }
        return cell.GetFormattedString().Trim();
    }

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

    public async Task<SharePointPushResult> PushDayAsync(
        int workbookId,
        DateOnly workDate,
        IReadOnlyList<int>? extraIds,
        CancellationToken ct)
    {
        var day = await db.WorkDays.Include(d => d.ClosedItems).Include(d => d.SharePointWorkbook)
            .FirstOrDefaultAsync(d => d.SharePointWorkbookId == workbookId && d.WorkDate == workDate, ct);
        if (day is null)
            throw new InvalidOperationException("Dia não encontrado. Salve o ponto antes de enviar.");
        if (string.IsNullOrWhiteSpace(day.StartTime) || string.IsNullOrWhiteSpace(day.EndTime))
            throw new InvalidOperationException("Informe entrada e fim do expediente antes de enviar.");

        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var project = ProjectPresetsHelper.ResolveProject(day, settings);
        var lunchOut = day.LunchOutTime ?? "12:00";
        var lunchIn = day.LunchInTime ?? "13:00";

        var ids = day.ClosedItems.Select(c => c.WiId).Distinct().ToList();
        if (extraIds is not null)
        {
            foreach (var id in extraIds)
            {
                if (!ids.Contains(id))
                    ids.Add(id);
            }
        }

        var bytes = await DownloadWorkbookAsync(day.SharePointWorkbook, ct);
        byte[] updatedBytes;
        await using (var read = new MemoryStream(bytes))
        {
            using var wb = new XLWorkbook(read);
            var sheetName = workDate.ToString("yyyy-MM");
            if (!wb.Worksheets.TryGetWorksheet(sheetName, out var ws))
                throw new InvalidOperationException($"Aba {sheetName} não encontrada na planilha.");
            ApplyDay(ws, day, lunchOut, lunchIn, ids, project);
            await using var write = new MemoryStream();
            wb.SaveAs(write);
            updatedBytes = write.ToArray();
        }

        var token = await graphAuth.GetAccessTokenAsync(ct);
        var shareUrl = string.IsNullOrWhiteSpace(day.SharePointWorkbook.ShareUrl)
            ? config["DAYCLOSE_SHAREPOINT_SHARE_URL"] ?? DefaultShareUrl
            : day.SharePointWorkbook.ShareUrl;
        await UploadWorkbookAsync(updatedBytes, token, shareUrl, ct);

        var punch = TimeHelpers.PunchHours(day.StartTime, day.EndTime, day.BreakMinutes, lunchOut, lunchIn);
        day.ProjectName = project;
        day.SharePointSentAt = DateTimeOffset.UtcNow;
        day.Status = "enviado";
        day.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var row = 6 + workDate.Day;
        log.LogInformation("SharePoint push {Date} row {Row} project {Project}", workDate, row, project);
        return new SharePointPushResult(
            workDate.ToString("yyyy-MM-dd"),
            row,
            workDate.ToString("yyyy-MM"),
            punch,
            project,
            ids);
    }

    static void ApplyDay(
        IXLWorksheet ws,
        WorkDay day,
        string lunchOut,
        string lunchIn,
        List<int> ids,
        string project)
    {
        var row = 6 + day.WorkDate.Day;
        ws.Cell(row, "E").Value = TimeHelpers.TimeToExcelFraction(day.StartTime);
        ws.Cell(row, "F").Value = TimeHelpers.TimeToExcelFraction(lunchOut);
        ws.Cell(row, "G").Value = TimeHelpers.TimeToExcelFraction(lunchIn);
        ws.Cell(row, "H").Value = TimeHelpers.TimeToExcelFraction(day.EndTime);
        var hrs = TimeHelpers.PunchHours(day.StartTime, day.EndTime, 0, lunchOut, lunchIn) ?? 0;
        ws.Cell(row, "P").Value = (double)(hrs / 24m);
        ws.Cell(row, "U").Value = project;
        ws.Cell(row, "V").Value = ids.Count > 0 ? string.Join(", ", ids) : null;
    }

    async Task UploadWorkbookAsync(byte[] content, string accessToken, string shareUrl, CancellationToken ct)
    {
        var metaUrl = ShareToDriveItemUrl(shareUrl);
        var client = httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromMinutes(2);
        client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

        var metaJson = await client.GetStringAsync(metaUrl, ct);
        using var doc = JsonDocument.Parse(metaJson);
        var driveId = doc.RootElement.GetProperty("parentReference").GetProperty("driveId").GetString();
        var itemId = doc.RootElement.GetProperty("id").GetString();
        if (driveId is null || itemId is null)
            throw new InvalidOperationException("Resposta Graph inesperada ao resolver planilha.");

        var uploadUrl =
            $"https://graph.microsoft.com/v1.0/drives/{driveId}/items/{itemId}/content";
        using var put = new ByteArrayContent(content);
        put.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        var up = await client.PutAsync(uploadUrl, put, ct);
        up.EnsureSuccessStatusCode();
    }

    static string ShareToDriveItemUrl(string shareUrl)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(shareUrl))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        return $"https://graph.microsoft.com/v1.0/shares/u!{encoded}/driveItem";
    }
}