using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sharepoint")]
public class SharePointController(SharePointExcelService excel) : ControllerBase
{
    [HttpPost("import/{yearMonth}")]
    public async Task<IActionResult> ImportMonth(string yearMonth, CancellationToken ct)
    {
        try
        {
            var n = await excel.ImportMonthAsync(yearMonth, ct);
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
}