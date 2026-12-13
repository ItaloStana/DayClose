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
        var history = HourlyRateHelper.Parse(s);
        return Ok(new
        {
            hourlyRateNormal = s.HourlyRateNormal,
            hourlyRateHistory = history.Select(e => new { effectiveFrom = e.EffectiveFrom, rate = e.Rate }),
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
        if (body.FixedExpenses is decimal exp)
            s.FixedExpenses = exp;
        if (body.NfTaxPercent is decimal nfPct)
            s.NfTaxPercent = Math.Clamp(nfPct, 0, 100);
        if (body.DefaultProject is not null)
            s.DefaultProject = body.DefaultProject;
        if (body.ProjectPresets is { Count: > 0 })
            s.ProjectPresetsJson = ProjectPresetsHelper.Serialize(body.ProjectPresets);

        if (body.HourlyRateHistory is { Count: > 0 })
        {
            foreach (var h in body.HourlyRateHistory)
            {
                if (!HourlyRateHelper.IsYearMonth(h.EffectiveFrom))
                    return BadRequest(new { error = $"Mês inválido: {h.EffectiveFrom}" });
            }
            var list = body.HourlyRateHistory
                .Select(h => new HourlyRateHelper.Entry(h.EffectiveFrom.Trim(), h.Rate))
                .ToList();
            HourlyRateHelper.ApplyHistory(s, list);
        }
        else if (body.NewHourlyRate is not null)
        {
            var nr = body.NewHourlyRate;
            if (nr.Rate <= 0)
                return BadRequest(new { error = "Valor da hora inválido." });
            var refYm = string.IsNullOrWhiteSpace(nr.ReferenceMonth)
                ? $"{DateTime.UtcNow.Year:D4}-{DateTime.UtcNow.Month:D2}"
                : nr.ReferenceMonth.Trim();
            try
            {
                var effective = HourlyRateHelper.EffectiveFromReference(refYm, nr.ApplyThisMonth);
                var history = HourlyRateHelper.Parse(s);
                var without = history.Where(e => e.EffectiveFrom != effective).ToList();
                without.Add(new HourlyRateHelper.Entry(effective, nr.Rate));
                HourlyRateHelper.ApplyHistory(s, without);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
        else if (body.HourlyRateNormal is decimal rate)
        {
            s.HourlyRateNormal = rate;
            var history = HourlyRateHelper.Parse(s);
            var without = history.Where(e => e.EffectiveFrom != "2000-01").ToList();
            without.Insert(0, new HourlyRateHelper.Entry("2000-01", rate));
            HourlyRateHelper.ApplyHistory(s, without);
        }

        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true, hourlyRateNormal = s.HourlyRateNormal });
    }

    public record SettingsUpdate(
        decimal? HourlyRateNormal,
        decimal? FixedExpenses,
        decimal? NfTaxPercent,
        string? DefaultProject,
        List<string>? ProjectPresets,
        List<HourlyRateEntryDto>? HourlyRateHistory,
        NewHourlyRateDto? NewHourlyRate);

    public record HourlyRateEntryDto(string EffectiveFrom, decimal Rate);

    public record NewHourlyRateDto(decimal Rate, string? ReferenceMonth, bool ApplyThisMonth);
}