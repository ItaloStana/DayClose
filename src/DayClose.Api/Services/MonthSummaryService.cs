using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class MonthSummaryService(AppDbContext db, AdoClient ado, ILogger<MonthSummaryService> log)
{
    public async Task<(PaymentCalculator.MonthForecast Forecast, int TaskCount, decimal HoursDecimal)> ComputeMonthMetricsAsync(
        int workbookId,
        string yearMonth,
        CancellationToken ct)
    {
        var (year, month) = ParseYm(yearMonth);
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var days = await db.WorkDays.AsNoTracking()
            .Include(d => d.ClosedItems)
            .Where(d => d.SharePointWorkbookId == workbookId && d.WorkDate >= start && d.WorkDate <= end)
            .ToListAsync(ct);

        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var rateHistory = HourlyRateHelper.Parse(settings);
        var hourly = HourlyRateHelper.RateForYearMonth(rateHistory, yearMonth, settings.HourlyRateNormal);
        var buckets = BuildBuckets(days);
        var allIds = buckets.SelectMany(b => b.Ids).Distinct().ToList();
        var meta = await LoadAdoMetaOrEmptyAsync(yearMonth, allIds, ct);
        var forecast = PaymentCalculator.Calculate(
            buckets, meta, hourly, settings.FixedExpenses, settings.NfTaxPercent);

        var taskCount = days
            .SelectMany(d => TimeHelpers.ParseWiIds(d.SharePointIds).Concat(d.ClosedItems.Select(c => c.WiId)))
            .Distinct()
            .Count();
        var hours = days.Sum(d => (double)(d.SharePointHours ?? PunchHours(d) ?? 0));
        return (forecast, taskCount, Math.Round((decimal)hours, 4));
    }

    public async Task<MonthDetailDto> GetMonthAsync(int workbookId, string yearMonth, CancellationToken ct)
    {
        var (year, month) = ParseYm(yearMonth);
        var start = new DateOnly(year, month, 1);
        var end = start.AddMonths(1).AddDays(-1);
        var days = await db.WorkDays.AsNoTracking()
            .Include(d => d.ClosedItems)
            .Where(d => d.SharePointWorkbookId == workbookId && d.WorkDate >= start && d.WorkDate <= end)
            .OrderBy(d => d.WorkDate)
            .ToListAsync(ct);

        var (forecast, monthTaskCount, _) = await ComputeMonthMetricsAsync(workbookId, yearMonth, ct);
        var dayDtos = days.Select(ToDayCalendar).ToList();

        return new MonthDetailDto(workbookId, yearMonth, dayDtos, forecast, monthTaskCount);
    }

    public async Task<MonthDetailDto> GetMonthWithPlaceholdersAsync(
        int workbookId,
        string yearMonth,
        CancellationToken ct)
    {
        var detail = await GetMonthAsync(workbookId, yearMonth, ct);
        var (year, month) = ParseYm(yearMonth);
        var dim = DateTime.DaysInMonth(year, month);
        var existing = detail.Days.ToDictionary(d => d.Day);
        var full = new List<DayCalendarDto>();
        for (var day = 1; day <= dim; day++)
        {
            if (existing.TryGetValue(day, out var dto))
                full.Add(dto);
            else
                full.Add(new DayCalendarDto(
                    $"{yearMonth}-{day:D2}",
                    day,
                    "vazio",
                    0,
                    0,
                    false,
                    0));
        }

        return detail with { Days = full };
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
        var taskCount = TimeHelpers.CountDeliveredTasks(
            d.SharePointIds, d.ClosedItems.Select(c => c.WiId));
        return new DayCalendarDto(
            d.WorkDate.ToString("yyyy-MM-dd"),
            d.WorkDate.Day,
            status,
            hours,
            cw,
            d.SharePointDoubled == true,
            taskCount);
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
public record DayCalendarDto(
    string Date,
    int Day,
    string Status,
    decimal Hours,
    decimal CompletedWork,
    bool Doubled,
    int TaskCount);
public record MonthDetailDto(
    int WorkbookId,
    string YearMonth,
    IReadOnlyList<DayCalendarDto> Days,
    PaymentCalculator.MonthForecast Forecast,
    int MonthTaskCount);