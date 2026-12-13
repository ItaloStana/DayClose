using DayClose.Api.Data;
using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/workbooks")]
public class WorkbooksController(
    SharePointWorkbookService workbooks,
    MonthSummaryService months,
    SharePointExcelService excel,
    DashboardService dashboard,
    AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await workbooks.ListForSidebarAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] WorkbookBody body, CancellationToken ct)
    {
        try
        {
            var wb = await workbooks.CreateAsync(body.Title, body.Url, ct);
            return Ok(new
            {
                wb.Id,
                wb.Title,
                downloadUrl = wb.DownloadUrl,
                shareUrl = wb.ShareUrl,
                sheetMonths = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson),
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] WorkbookUpdate body, CancellationToken ct)
    {
        try
        {
            var wb = await workbooks.UpdateAsync(id, body.Title, body.Url, ct);
            return Ok(new
            {
                wb.Id,
                wb.Title,
                sheetMonths = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson),
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await workbooks.DeleteAsync(id, ct);
        return Ok(new { ok = true });
    }

    [HttpPost("{id:int}/refresh-sheets")]
    public async Task<IActionResult> RefreshSheets(int id, CancellationToken ct)
    {
        try
        {
            var list = await workbooks.RefreshSheetsAsync(id, ct);
            return Ok(new { sheetMonths = list });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao ler abas");
        }
    }

    [HttpPost("{id:int}/import")]
    public async Task<IActionResult> ImportAll(int id, CancellationToken ct)
    {
        try
        {
            var n = await workbooks.ImportAllAsync(id, ct);
            return Ok(new { importedDays = n });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao importar SharePoint");
        }
    }

    [HttpPost("{id:int}/import/{yearMonth}")]
    public async Task<IActionResult> ImportMonth(int id, string yearMonth, CancellationToken ct)
    {
        try
        {
            var wb = await workbooks.GetRequiredAsync(id, ct);
            var n = await excel.ImportMonthAsync(wb, yearMonth, ct);
            return Ok(new { importedDays = n });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao importar SharePoint");
        }
    }

    [HttpGet("{id:int}/dashboard")]
    public async Task<IActionResult> Dashboard(int id, CancellationToken ct)
    {
        try
        {
            return Ok(await dashboard.GetPayloadAsync(id, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao carregar dashboard");
        }
    }

    [HttpGet("{id:int}/hourly-rates")]
    public async Task<IActionResult> GetHourlyRates(int id, CancellationToken ct)
    {
        var wb = await workbooks.GetRequiredAsync(id, ct);
        var settings = await db.Settings.AsNoTracking().FirstAsync(ct);
        var history = HourlyRateHelper.ParseWorkbook(wb, settings);
        var months = SharePointUrlHelper.ParseSheetMonthsJson(wb.SheetMonthsJson);
        return Ok(new
        {
            workbookId = wb.Id,
            hourlyRateNormal = HourlyRateHelper.FallbackRate(wb, settings),
            hourlyRateHistory = history.Select(e => new { effectiveFrom = e.EffectiveFrom, rate = e.Rate }),
            sheetMonths = months,
        });
    }

    [HttpPut("{id:int}/hourly-rates")]
    public async Task<IActionResult> PutHourlyRates(int id, [FromBody] WorkbookHourlyRatesBody body, CancellationToken ct)
    {
        var wb = await workbooks.GetRequiredAsync(id, ct);
        var settings = await db.Settings.FirstAsync(ct);

        if (body.HourlyRateHistory is { Count: > 0 })
        {
            foreach (var h in body.HourlyRateHistory)
            {
                if (!HourlyRateHelper.IsYearMonth(h.EffectiveFrom))
                    return BadRequest(new { error = $"Mês inválido: {h.EffectiveFrom}" });
            }
            var list = body.HourlyRateHistory
                .Select(h => new HourlyRateHelper.Entry(h.EffectiveFrom.Trim(), h.Rate))
                .ToList();
            HourlyRateHelper.ApplyWorkbookHistory(wb, settings, list);
        }
        else if (body.NewHourlyRate is not null)
        {
            var nr = body.NewHourlyRate;
            if (nr.Rate <= 0)
                return BadRequest(new { error = "Valor da hora inválido." });
            var refYm = string.IsNullOrWhiteSpace(nr.ReferenceMonth)
                ? $"{DateTime.UtcNow.Year:D4}-{DateTime.UtcNow.Month:D2}"
                : nr.ReferenceMonth.Trim();
            var effective = HourlyRateHelper.EffectiveFromReference(refYm, nr.ApplyThisMonth);
            var history = HourlyRateHelper.ParseWorkbook(wb, settings);
            var without = history.Where(e => e.EffectiveFrom != effective).ToList();
            without.Add(new HourlyRateHelper.Entry(effective, nr.Rate));
            HourlyRateHelper.ApplyWorkbookHistory(wb, settings, without);
        }
        else
            return BadRequest(new { error = "Envie hourlyRateHistory ou newHourlyRate." });

        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true, hourlyRateNormal = wb.HourlyRateNormal });
    }

    [HttpGet("{id:int}/months/{yearMonth}")]
    public async Task<IActionResult> GetMonth(int id, string yearMonth, CancellationToken ct)
    {
        try
        {
            return Ok(await months.GetMonthWithPlaceholdersAsync(id, yearMonth, ct));
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao carregar mês");
        }
    }

    public record WorkbookBody(string Title, string Url);

    public record WorkbookUpdate(string? Title, string? Url);

    public record WorkbookHourlyRatesBody(
        List<HourlyRateEntryDto>? HourlyRateHistory,
        NewHourlyRateDto? NewHourlyRate);

    public record HourlyRateEntryDto(string EffectiveFrom, decimal Rate);

    public record NewHourlyRateDto(decimal Rate, string? ReferenceMonth, bool ApplyThisMonth);
}