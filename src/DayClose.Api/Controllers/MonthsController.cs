using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/months")]
public class MonthsController(MonthSummaryService months) : ControllerBase
{
    [HttpGet("{workbookId:int}/{yearMonth}")]
    public async Task<IActionResult> Get(int workbookId, string yearMonth, CancellationToken ct)
    {
        try
        {
            return Ok(await months.GetMonthWithPlaceholdersAsync(workbookId, yearMonth, ct));
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao carregar mês");
        }
    }
}