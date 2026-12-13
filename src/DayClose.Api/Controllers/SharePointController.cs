using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sharepoint")]
public class SharePointController(SharePointExcelService excel) : ControllerBase
{
    [HttpPost("push/{date}")]
    public async Task<IActionResult> PushDay(
        string date,
        [FromQuery] int workbookId,
        [FromBody] SharePointPushBody? body,
        CancellationToken ct)
    {
        if (!DateOnly.TryParse(date, out var workDate))
            return BadRequest();
        if (workbookId <= 0)
            return BadRequest(new { error = "Informe workbookId." });
        try
        {
            var result = await excel.PushDayAsync(workbookId, workDate, body?.ExtraIds, ct);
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