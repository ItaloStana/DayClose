using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/ado")]
public class AdoController(AdoClient ado) : ControllerBase
{
    [HttpPost("poll")]
    public async Task<IActionResult> Poll(CancellationToken ct) =>
        Ok(await ado.PollClosedAsync(ct));
}