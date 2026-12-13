using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class DashboardService(AppDbContext db, MonthSummaryService months)
{
    public async Task<DashboardDto> GetAsync(int workbookId, int? year, string scope, CancellationToken ct)
    {
        var y = year ?? DateTime.Now.Year;
        var wb = await db.SharePointWorkbooks.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workbookId, ct)
            ?? throw new InvalidOperationException("Planilha não encontrada.");

        var sheetMonths = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson);
        var candidates = sheetMonths
            .Where(m => m.StartsWith($"{y}-", StringComparison.Ordinal))
            .OrderByDescending(m => m)
            .ToList();

        if (candidates.Count == 0)
        {
            candidates = await db.WorkDays.AsNoTracking()
                .Where(d => d.SharePointWorkbookId == workbookId && d.WorkDate.Year == y)
                .Select(d => $"{d.WorkDate.Year:D4}-{d.WorkDate.Month:D2}")
                .Distinct()
                .OrderByDescending(x => x)
                .ToListAsync(ct);
        }

        var yearMonthsAll = sheetMonths
            .Where(m => m.StartsWith($"{y}-", StringComparison.Ordinal))
            .Union(
                await db.WorkDays.AsNoTracking()
                    .Where(d => d.SharePointWorkbookId == workbookId && d.WorkDate.Year == y)
                    .Select(d => $"{d.WorkDate.Year:D4}-{d.WorkDate.Month:D2}")
                    .ToListAsync(ct))
            .Distinct()
            .OrderBy(m => m)
            .ToList();

        if (string.Equals(scope, "last3", StringComparison.OrdinalIgnoreCase))
        {
            var recent = yearMonthsAll.OrderByDescending(m => m).Take(3).OrderBy(m => m).ToList();
            candidates = recent;
        }
        else
            candidates = yearMonthsAll;

        var rows = new List<DashboardMonthRow>();
        foreach (var ym in candidates)
            rows.Add(await BuildRowAsync(workbookId, ym, ct));

        decimal yearTotal = 0;
        var yearTasks = 0;
        foreach (var ym in yearMonthsAll)
        {
            var (forecast, taskCount, _) = await months.ComputeMonthMetricsAsync(workbookId, ym, ct);
            yearTotal += forecast.InvoiceTotal;
            yearTasks += taskCount;
        }

        var nowYm = $"{DateTime.Now.Year:D4}-{DateTime.Now.Month:D2}";
        DashboardMonthRow? current = null;
        if (workbookId > 0)
        {
            current = await BuildRowAsync(workbookId, nowYm, ct);
        }

        DashboardMonthRow? highest = null;
        DashboardMonthRow? lowest = null;
        if (rows.Count > 0)
        {
            highest = rows.OrderByDescending(r => r.InvoiceTotal).First();
            lowest = rows.OrderBy(r => r.InvoiceTotal).First();
            if (highest.InvoiceTotal == lowest.InvoiceTotal)
                lowest = null;
        }

        return new DashboardDto(y, scope, wb.Title, current, rows, highest, lowest, yearTotal, yearTasks);
    }

    async Task<DashboardMonthRow> BuildRowAsync(int workbookId, string ym, CancellationToken ct)
    {
        var (forecast, taskCount, hoursDecimal) = await months.ComputeMonthMetricsAsync(workbookId, ym, ct);
        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var history = HourlyRateHelper.Parse(settings);
        var rate = HourlyRateHelper.RateForYearMonth(history, ym, settings.HourlyRateNormal);
        return new DashboardMonthRow(ym, forecast.InvoiceTotal, forecast.TotalHoursText, hoursDecimal, taskCount, rate);
    }
}

public record DashboardMonthRow(
    string YearMonth,
    decimal InvoiceTotal,
    string HoursText,
    decimal HoursDecimal,
    int TaskCount,
    decimal HourlyRate);

public record DashboardDto(
    int Year,
    string Scope,
    string WorkbookTitle,
    DashboardMonthRow? CurrentMonth,
    IReadOnlyList<DashboardMonthRow> Months,
    DashboardMonthRow? HighestMonth,
    DashboardMonthRow? LowestMonth,
    decimal YearTotalInvoice,
    int YearTaskCount);