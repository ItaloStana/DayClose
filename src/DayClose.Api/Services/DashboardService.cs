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

        if (string.Equals(scope, "last3", StringComparison.OrdinalIgnoreCase))
            candidates = candidates.Take(3).OrderBy(m => m).ToList();
        else
            candidates = candidates.OrderBy(m => m).ToList();

        var rows = new List<DashboardMonthRow>();
        foreach (var ym in candidates)
        {
            var (forecast, taskCount, hoursDecimal) = await months.ComputeMonthMetricsAsync(workbookId, ym, ct);
            rows.Add(new DashboardMonthRow(
                ym,
                forecast.InvoiceTotal,
                forecast.TotalHoursText,
                hoursDecimal,
                taskCount));
        }

        var nowYm = $"{DateTime.Now.Year:D4}-{DateTime.Now.Month:D2}";
        DashboardMonthRow? current = null;
        if (workbookId > 0)
        {
            var (f, tasks, hrs) = await months.ComputeMonthMetricsAsync(workbookId, nowYm, ct);
            current = new DashboardMonthRow(nowYm, f.InvoiceTotal, f.TotalHoursText, hrs, tasks);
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

        return new DashboardDto(y, scope, wb.Title, current, rows, highest, lowest);
    }
}

public record DashboardMonthRow(
    string YearMonth,
    decimal InvoiceTotal,
    string HoursText,
    decimal HoursDecimal,
    int TaskCount);

public record DashboardDto(
    int Year,
    string Scope,
    string WorkbookTitle,
    DashboardMonthRow? CurrentMonth,
    IReadOnlyList<DashboardMonthRow> Months,
    DashboardMonthRow? HighestMonth,
    DashboardMonthRow? LowestMonth);