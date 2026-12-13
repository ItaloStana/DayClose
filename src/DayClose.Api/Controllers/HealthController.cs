using Microsoft.AspNetCore.Mvc;

namespace DayClose.Api.Controllers;

[ApiController]
public class HealthController : ControllerBase
{
    [HttpGet("/api/health")]
    public IActionResult Health() => Ok(new { status = "ok" });
}