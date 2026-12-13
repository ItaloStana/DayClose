using DayClose.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/settings")]
public class SettingsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var s = await db.Settings.AsNoTracking().FirstAsync(ct);
        return Ok(new
        {
            hourlyRateNormal = s.HourlyRateNormal,
            fixedExpenses = s.FixedExpenses,
            defaultProject = s.DefaultProject,
            lastAdoPollUtc = s.LastAdoPollUtc,
        });
    }

    [HttpPut]
    public async Task<IActionResult> Put([FromBody] SettingsUpdate body, CancellationToken ct)
    {
        var s = await db.Settings.FirstAsync(ct);
        if (body.HourlyRateNormal is decimal rate)
            s.HourlyRateNormal = rate;
        if (body.FixedExpenses is decimal exp)
            s.FixedExpenses = exp;
        if (body.DefaultProject is not null)
            s.DefaultProject = body.DefaultProject;
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    public record SettingsUpdate(decimal? HourlyRateNormal, decimal? FixedExpenses, string? DefaultProject);
}