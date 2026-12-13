using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class SharePointWorkbookService(AppDbContext db, SharePointExcelService excel)
{
    public async Task<SharePointWorkbook> GetRequiredAsync(int id, CancellationToken ct) =>
        await db.SharePointWorkbooks.FirstOrDefaultAsync(w => w.Id == id, ct)
        ?? throw new InvalidOperationException("Planilha SharePoint não encontrada.");

    public async Task<List<WorkbookSidebarDto>> ListForSidebarAsync(CancellationToken ct)
    {
        var books = await db.SharePointWorkbooks.AsNoTracking()
            .OrderBy(w => w.Title)
            .ToListAsync(ct);
        if (books.Count == 0)
            return [];

        var result = new List<WorkbookSidebarDto>();
        foreach (var wb in books)
        {
            var sheetMonths = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson);
            var dayRows = await db.WorkDays.AsNoTracking()
                .Where(d => d.SharePointWorkbookId == wb.Id)
                .ToListAsync(ct);
            var monthsWithData = dayRows
                .GroupBy(d => $"{d.WorkDate.Year:D4}-{d.WorkDate.Month:D2}")
                .Select(g => g.Key)
                .ToHashSet(StringComparer.Ordinal);
            var allMonths = sheetMonths
                .Union(monthsWithData)
                .Distinct()
                .OrderByDescending(x => x)
                .ToList();

            var monthItems = allMonths.Select(ym =>
            {
                var (y, m) = ParseYm(ym);
                var start = new DateOnly(y, m, 1);
                var end = start.AddMonths(1).AddDays(-1);
                var days = dayRows.Where(d => d.WorkDate >= start && d.WorkDate <= end).ToList();
                var total = days.Sum(d => (double)(d.SharePointHours ?? 0));
                return new MonthListItem(ym, TimeHelpers.FormatHours((decimal)total), days.Count);
            }).ToList();

            result.Add(new WorkbookSidebarDto(wb.Id, wb.Title, monthItems));
        }

        return result;
    }

    public async Task<SharePointWorkbook> CreateAsync(string title, string url, CancellationToken ct)
    {
        var (download, share) = SharePointUrlHelper.NormalizePair(url);
        var trimmedTitle = title.Trim();
        if (string.IsNullOrEmpty(trimmedTitle))
            throw new InvalidOperationException("Informe um nome para a planilha.");

        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var wb = new SharePointWorkbook
        {
            Title = trimmedTitle,
            DownloadUrl = download,
            ShareUrl = share,
            HourlyRateNormal = settings.HourlyRateNormal,
            HourlyRateHistoryJson = settings.HourlyRateHistoryJson is { Length: > 2 }
                ? settings.HourlyRateHistoryJson
                : HourlyRateHelper.Serialize([new HourlyRateHelper.Entry("2000-01", settings.HourlyRateNormal)]),
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        db.SharePointWorkbooks.Add(wb);
        await db.SaveChangesAsync(ct);
        await RefreshSheetsAsync(wb.Id, ct);
        return await GetRequiredAsync(wb.Id, ct);
    }

    public async Task<SharePointWorkbook> UpdateAsync(int id, string? title, string? url, CancellationToken ct)
    {
        var wb = await GetRequiredAsync(id, ct);
        if (!string.IsNullOrWhiteSpace(title))
            wb.Title = title.Trim();
        if (!string.IsNullOrWhiteSpace(url))
        {
            var (download, share) = SharePointUrlHelper.NormalizePair(url);
            wb.DownloadUrl = download;
            wb.ShareUrl = share;
        }
        wb.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        if (!string.IsNullOrWhiteSpace(url))
            await RefreshSheetsAsync(id, ct);
        return wb;
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var wb = await GetRequiredAsync(id, ct);
        db.SharePointWorkbooks.Remove(wb);
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<string>> RefreshSheetsAsync(int id, CancellationToken ct)
    {
        var wb = await GetRequiredAsync(id, ct);
        var months = await excel.ListMonthSheetsAsync(wb, ct);
        wb.SheetMonthsJson = SharePointUrlHelper.SerializeSheetMonths(months);
        wb.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return months;
    }

    public async Task<int> ImportAllAsync(int id, CancellationToken ct)
    {
        var wb = await GetRequiredAsync(id, ct);
        var months = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson);
        if (months.Count == 0)
            months = (await RefreshSheetsAsync(id, ct)).ToList();
        var total = 0;
        foreach (var ym in months)
            total += await excel.ImportMonthAsync(wb, ym, ct);
        return total;
    }

    static (int year, int month) ParseYm(string ym)
    {
        var parts = ym.Split('-');
        return (int.Parse(parts[0]), int.Parse(parts[1]));
    }
}

public record WorkbookSidebarDto(int Id, string Title, IReadOnlyList<MonthListItem> Months);