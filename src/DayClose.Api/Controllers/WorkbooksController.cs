using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/workbooks")]
public class WorkbooksController(
    SharePointWorkbookService workbooks,
    MonthSummaryService months,
    SharePointExcelService excel,
    DashboardService dashboard) : ControllerBase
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
    public async Task<IActionResult> Dashboard(int id, [FromQuery] int? year, [FromQuery] string scope, CancellationToken ct)
    {
        try
        {
            var s = string.IsNullOrWhiteSpace(scope) ? "last3" : scope;
            return Ok(await dashboard.GetAsync(id, year, s, ct));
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
}