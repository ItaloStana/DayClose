using DayClose.Api.Data;
using DayClose.Api.Services;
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
            nfTaxPercent = s.NfTaxPercent,
            defaultProject = s.DefaultProject,
            projectPresets = ProjectPresetsHelper.Parse(s.ProjectPresetsJson),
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
        if (body.NfTaxPercent is decimal nfPct)
            s.NfTaxPercent = Math.Clamp(nfPct, 0, 100);
        if (body.DefaultProject is not null)
            s.DefaultProject = body.DefaultProject;
        if (body.ProjectPresets is { Count: > 0 })
            s.ProjectPresetsJson = ProjectPresetsHelper.Serialize(body.ProjectPresets);
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    public record SettingsUpdate(
        decimal? HourlyRateNormal,
        decimal? FixedExpenses,
        decimal? NfTaxPercent,
        string? DefaultProject,
        List<string>? ProjectPresets);
}