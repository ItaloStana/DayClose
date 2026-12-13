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

    [HttpPost("push/{date}")]
    public async Task<IActionResult> PushDay(string date, [FromBody] SharePointPushBody? body, CancellationToken ct)
    {
        if (!DateOnly.TryParse(date, out var workDate))
            return BadRequest();
        try
        {
            var result = await excel.PushDayAsync(workDate, body?.ExtraIds, ct);
            return Ok(new
            {
                ok = true,
                result.WorkDate,
                result.Row,
                result.Sheet,
                punchHours = result.PunchHours,
                project = result.Project,
                ids = result.Ids,
            });
        }
        catch (DeviceCodeRequiredException dc)
        {
            return StatusCode(428, new
            {
                needsMicrosoftLogin = true,
                flowId = dc.FlowId,
                userCode = dc.UserCode,
                verificationUri = dc.VerificationUri,
                message = dc.Message,
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return Problem(detail: ex.Message, statusCode: 500, title: "Falha ao enviar SharePoint");
        }
    }

    public record SharePointPushBody(int[]? ExtraIds);
}