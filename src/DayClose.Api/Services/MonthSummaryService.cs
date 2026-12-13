using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class MonthSummaryService(AppDbContext db, AdoClient ado, ILogger<MonthSummaryService> log)
{
    public async Task<List<MonthListItem>> ListMonthsAsync(CancellationToken ct)
    {
        var dates = await db.WorkDays.AsNoTracking()
            .Select(d => d.WorkDate)
            .ToListAsync(ct);
        var fromSp = dates.Select(d => $"{d.Year:D4}-{d.Month:D2}").Distinct().OrderByDescending(x => x).ToList();
        if (fromSp.Count == 0)
            fromSp.Add($"{DateTime.Now.Year:D4}-{DateTime.Now.Month:D2}");

        var items = new List<MonthListItem>();
        foreach (var ym in fromSp)
        {
            var (year, month) = ParseYm(ym);
            var start = new DateOnly(year, month, 1);
            var end = start.AddMonths(1).AddDays(-1);
            var days = await db.WorkDays.AsNoTracking()
                .Where(d => d.WorkDate >= start && d.WorkDate <= end)
                .ToListAsync(ct);
            var totalHours = days.Sum(d => (double)(d.SharePointHours ?? PunchHours(d) ?? 0));
            items.Add(new MonthListItem(ym, TimeHelpers.FormatHours((decimal)totalHours), days.Count));
        }
        return items;
    }

    public async Task<MonthDetailDto> GetMonthAsync(string yearMonth, CancellationToken ct)
    {
        var (year, month) = ParseYm(yearMonth);
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var days = await db.WorkDays.AsNoTracking()
            .Include(d => d.ClosedItems)
            .Where(d => d.WorkDate >= start && d.WorkDate <= end)
            .OrderBy(d => d.WorkDate)
            .ToListAsync(ct);

        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var dayDtos = days.Select(d => ToDayCalendar(d)).ToList();
        var buckets = BuildBuckets(days);
        var allIds = buckets.SelectMany(b => b.Ids).Distinct().ToList();
        var meta = await LoadAdoMetaOrEmptyAsync(yearMonth, allIds, ct);
        var forecast = PaymentCalculator.Calculate(
            buckets, meta, settings.HourlyRateNormal, settings.FixedExpenses, settings.NfTaxPercent);

        return new MonthDetailDto(yearMonth, dayDtos, forecast);
    }

    async Task<Dictionary<int, PaymentCalculator.WiMeta>> LoadAdoMetaOrEmptyAsync(
        string yearMonth,
        List<int> allIds,
        CancellationToken ct)
    {
        if (allIds.Count == 0)
            return new Dictionary<int, PaymentCalculator.WiMeta>();
        if (!ado.IsConfigured)
        {
            log.LogWarning("ADO não configurado; projeção do mês {Ym} sem regra 2º bug", yearMonth);
            return new Dictionary<int, PaymentCalculator.WiMeta>();
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(25));
            return await ado.FetchMetaForIdsAsync(allIds, timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            log.LogWarning("Timeout ao buscar metadados ADO para {Ym} ({Count} IDs)", yearMonth, allIds.Count);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Falha ao buscar metadados ADO para {Ym}; calendário segue sem 2º bug", yearMonth);
        }

        return new Dictionary<int, PaymentCalculator.WiMeta>();
    }

    static List<PaymentCalculator.DayBucket> BuildBuckets(List<WorkDay> days)
    {
        var list = new List<PaymentCalculator.DayBucket>();
        foreach (var d in days)
        {
            decimal hours;
            bool isYellow;
            IReadOnlyList<int> ids;
            if (d.SharePointHours is decimal spH)
            {
                hours = spH;
                isYellow = d.SharePointDoubled == true;
                ids = TimeHelpers.ParseWiIds(d.SharePointIds).Distinct().ToList();
            }
            else
            {
                hours = PunchHours(d) ?? 0;
                isYellow = d.SharePointDoubled == true;
                ids = d.ClosedItems.Select(c => c.WiId).Distinct().ToList();
            }
            if (hours > 0)
                list.Add(new PaymentCalculator.DayBucket(d.WorkDate, isYellow, hours, ids));
        }
        return list;
    }

    static DayCalendarDto ToDayCalendar(WorkDay d)
    {
        var punch = PunchHours(d);
        var hours = d.SharePointHours ?? punch ?? 0;
        var cw = d.ClosedItems.Sum(c => c.CompletedWork ?? 0);
        var status = hours <= 0 ? "vazio" :
            d.SharePointDoubled == true ? "dobrado" :
            cw > hours ? "gap" : "ok";
        return new DayCalendarDto(
            d.WorkDate.ToString("yyyy-MM-dd"),
            d.WorkDate.Day,
            status,
            hours,
            cw,
            d.SharePointDoubled == true);
    }

    static decimal? PunchHours(WorkDay d) =>
        TimeHelpers.PunchHours(d.StartTime, d.EndTime, d.BreakMinutes, d.LunchOutTime, d.LunchInTime);

    static (int year, int month) ParseYm(string ym)
    {
        var parts = ym.Split('-');
        return (int.Parse(parts[0]), int.Parse(parts[1]));
    }
}

public record MonthListItem(string YearMonth, string TotalHours, int DayCount);
public record DayCalendarDto(string Date, int Day, string Status, decimal Hours, decimal CompletedWork, bool Doubled);
public record MonthDetailDto(string YearMonth, IReadOnlyList<DayCalendarDto> Days, PaymentCalculator.MonthForecast Forecast);