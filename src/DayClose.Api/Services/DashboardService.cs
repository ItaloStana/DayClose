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
        var fromDb = await db.WorkDays.AsNoTracking()
            .Where(d => d.SharePointWorkbookId == workbookId)
            .Select(d => $"{d.WorkDate.Year:D4}-{d.WorkDate.Month:D2}")
            .Distinct()
            .ToListAsync(ct);

        var allMonthsDesc = sheetMonths.Union(fromDb).Distinct().OrderByDescending(m => m).ToList();
        var nowYm = $"{DateTime.Now.Year:D4}-{DateTime.Now.Month:D2}";
        var upToNow = allMonthsDesc.Where(m => string.CompareOrdinal(m, nowYm) <= 0).ToList();

        var normalizedScope = scope.ToLowerInvariant() switch
        {
            "last6" => "last6",
            "ytd" => "ytd",
            _ => "last3",
        };

        List<string> candidates = normalizedScope switch
        {
            "last3" => upToNow.Take(3).OrderBy(m => m).ToList(),
            "last6" => upToNow.Take(6).OrderBy(m => m).ToList(),
            _ => upToNow
                .Where(m => m.StartsWith($"{y}-", StringComparison.Ordinal))
                .OrderBy(m => m)
                .ToList(),
        };

        var periodLabel = normalizedScope switch
        {
            "last3" => "Últimos 3 meses",
            "last6" => "Últimos 6 meses",
            _ => $"Desde janeiro de {y}",
        };

        var rows = new List<DashboardMonthRow>();
        foreach (var ym in candidates)
            rows.Add(await BuildRowAsync(workbookId, ym, ct));

        decimal periodTotal = rows.Sum(r => r.InvoiceTotal);
        var periodTasks = rows.Sum(r => r.TaskCount);

        DashboardMonthRow? current = null;
        if (workbookId > 0 && HourlyRateHelper.IsYearMonth(nowYm))
            current = await BuildRowAsync(workbookId, nowYm, ct);

        DashboardMonthRow? highest = null;
        DashboardMonthRow? lowest = null;
        if (rows.Count > 0)
        {
            highest = rows.OrderByDescending(r => r.InvoiceTotal).First();
            lowest = rows.OrderBy(r => r.InvoiceTotal).First();
            if (highest.InvoiceTotal == lowest.InvoiceTotal)
                lowest = null;
        }

        return new DashboardDto(y, normalizedScope, periodLabel, wb.Title, current, rows, highest, lowest, periodTotal, periodTasks);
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
    string PeriodLabel,
    string WorkbookTitle,
    DashboardMonthRow? CurrentMonth,
    IReadOnlyList<DashboardMonthRow> Months,
    DashboardMonthRow? HighestMonth,
    DashboardMonthRow? LowestMonth,
    decimal PeriodTotalInvoice,
    int PeriodTaskCount);