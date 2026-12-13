using DayClose.Api.Data;
using DayClose.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DayClose.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/days")]
public class DaysController(AppDbContext db) : ControllerBase
{
    [HttpGet("{date}")]
    public async Task<IActionResult> Get(string date, [FromQuery] int workbookId, CancellationToken ct)
    {
        if (!DateOnly.TryParse(date, out var workDate))
            return BadRequest();
        if (workbookId <= 0)
            return BadRequest(new { error = "Informe workbookId." });
        var day = await db.WorkDays.Include(d => d.ClosedItems)
            .FirstOrDefaultAsync(d => d.SharePointWorkbookId == workbookId && d.WorkDate == workDate, ct);
        if (day is null)
            return Ok(new { workDate = date, workbookId, closedItems = Array.Empty<object>() });
        var punch = TimeHelpers.PunchHours(day.StartTime, day.EndTime, day.BreakMinutes, day.LunchOutTime, day.LunchInTime);
        return Ok(new
        {
            workDate = day.WorkDate.ToString("yyyy-MM-dd"),
            startTime = day.StartTime,
            lunchOutTime = day.LunchOutTime,
            lunchInTime = day.LunchInTime,
            endTime = day.EndTime,
            breakMinutes = day.BreakMinutes,
            projectName = day.ProjectName,
            sharePointSentAt = day.SharePointSentAt,
            punchHours = punch,
            sharePointHours = day.SharePointHours,
            sharePointDoubled = day.SharePointDoubled,
            sharePointIds = day.SharePointIds,
            status = day.Status,
            closedItems = day.ClosedItems.OrderByDescending(c => c.ClosedAt).Select(c => new
            {
                c.WiId,
                c.Title,
                c.WorkItemType,
                c.CompletedWork,
                c.OriginalEstimate,
                c.IsEstimativa,
                closedAt = c.ClosedAt.ToString("O"),
            }),
        });
    }

    [HttpPut("{date}")]
    public async Task<IActionResult> Put(string date, [FromQuery] int workbookId, [FromBody] DayUpdate body, CancellationToken ct)
    {
        if (!DateOnly.TryParse(date, out var workDate))
            return BadRequest();
        if (workbookId <= 0)
            return BadRequest(new { error = "Informe workbookId." });
        if (await db.SharePointWorkbooks.FindAsync([workbookId], ct) is null)
            return BadRequest(new { error = "Planilha não encontrada." });
        var day = await db.WorkDays.FirstOrDefaultAsync(
            d => d.SharePointWorkbookId == workbookId && d.WorkDate == workDate, ct);
        if (day is null)
        {
            day = new WorkDay { WorkDate = workDate, SharePointWorkbookId = workbookId };
            db.WorkDays.Add(day);
        }
        day.StartTime = body.StartTime;
        day.LunchOutTime = body.LunchOutTime;
        day.LunchInTime = body.LunchInTime;
        day.EndTime = body.EndTime;
        day.BreakMinutes = body.BreakMinutes;
        if (body.ProjectName is not null)
            day.ProjectName = string.IsNullOrWhiteSpace(body.ProjectName) ? null : body.ProjectName.Trim();
        day.Status = body.Status ?? day.Status;
        day.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    public record DayUpdate(
        string? StartTime,
        string? LunchOutTime,
        string? LunchInTime,
        string? EndTime,
        int BreakMinutes,
        string? ProjectName,
        string? Status);
}