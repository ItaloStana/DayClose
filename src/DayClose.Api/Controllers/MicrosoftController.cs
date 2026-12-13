using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/microsoft")]
public class MicrosoftController(MicrosoftGraphAuthService graph) : ControllerBase
{
    [HttpPost("complete")]
    public async Task<IActionResult> Complete([FromBody] MicrosoftComplete body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.FlowId))
            return BadRequest();
        try
        {
            await graph.CompleteDeviceFlowAsync(body.FlowId, ct);
            return Ok(new { ok = true });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    public record MicrosoftComplete(string FlowId);
}