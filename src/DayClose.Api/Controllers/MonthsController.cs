using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/months")]
public class MonthsController(MonthSummaryService months) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct) =>
        Ok(await months.ListMonthsAsync(ct));

    [HttpGet("{yearMonth}")]
    public async Task<IActionResult> Get(string yearMonth, CancellationToken ct) =>
        Ok(await months.GetMonthAsync(yearMonth, ct));
}