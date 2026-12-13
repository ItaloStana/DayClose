using DayClose.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Services;

public class DashboardService(AppDbContext db, MonthSummaryService months)
{
  /// <summary>Todos os meses de uma vez (filtro fica no front).</summary>
    public async Task<DashboardPayloadDto> GetPayloadAsync(int workbookId, CancellationToken ct)
    {
        var wb = await db.SharePointWorkbooks.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workbookId, ct)
            ?? throw new InvalidOperationException("Planilha não encontrada.");

        var allMonths = await months.ComputeDashboardMonthsAsync(workbookId, ct);
        var nowYm = $"{DateTime.Now.Year:D4}-{DateTime.Now.Month:D2}";
        var current = allMonths.LastOrDefault(m => m.YearMonth == nowYm);

        return new DashboardPayloadDto(wb.Id, wb.Title, current, allMonths);
    }
}

public record DashboardPayloadDto(
    int WorkbookId,
    string WorkbookTitle,
    DashboardMonthRow? CurrentMonth,
    IReadOnlyList<DashboardMonthRow> AllMonths);

public record DashboardMonthRow(
    string YearMonth,
    decimal InvoiceGross,
    decimal InvoiceTotal,
    string HoursText,
    decimal HoursDecimal,
    int TaskCount,
    decimal HourlyRate);