using System.Globalization;
using System.Text.RegularExpressions;

namespace DayClose.Api.Services;

public static class TimeHelpers
{
    public static decimal? PunchHours(string? start, string? end, int breakMinutes, string? lunchOut = null, string? lunchIn = null)
    {
        if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
            return null;
        if (!TryParseHm(start, out var s) || !TryParseHm(end, out var e))
            return null;

        if (!string.IsNullOrWhiteSpace(lunchOut) && !string.IsNullOrWhiteSpace(lunchIn) &&
            TryParseHm(lunchOut, out var lo) && TryParseHm(lunchIn, out var li))
        {
            if (lo <= s || li <= lo || e <= li)
                return null;
            var morning = lo - s;
            var afternoon = e - li;
            return Math.Round((decimal)(morning + afternoon).TotalHours, 4);
        }

        var span = e - s - TimeSpan.FromMinutes(breakMinutes);
        if (span.TotalMinutes <= 0)
            return null;
        return Math.Round((decimal)span.TotalHours, 4);
    }

    public static (string MorningText, string AfternoonText, string TotalText)? PunchSegments(
        string? start, string? end, string? lunchOut, string? lunchIn)
    {
        if (string.IsNullOrWhiteSpace(start) || string.IsNullOrWhiteSpace(end))
            return null;
        if (!TryParseHm(start, out var s) || !TryParseHm(end, out var e))
            return null;
        if (string.IsNullOrWhiteSpace(lunchOut) || string.IsNullOrWhiteSpace(lunchIn) ||
            !TryParseHm(lunchOut, out var lo) || !TryParseHm(lunchIn, out var li))
            return null;
        if (lo <= s || li <= lo || e <= li)
            return null;
        return (FormatHours((decimal)(lo - s).TotalHours), FormatHours((decimal)(e - li).TotalHours),
            FormatHours((decimal)(lo - s + e - li).TotalHours));
    }

    public static bool TryParseHm(string text, out TimeSpan time)
    {
        time = default;
        if (!TimeSpan.TryParseExact(text.Trim(), @"h\:m", CultureInfo.InvariantCulture, out time))
        {
            if (!TimeSpan.TryParse(text.Trim(), CultureInfo.InvariantCulture, out time))
                return false;
        }
        return true;
    }

    public static double TimeToExcelFraction(string? hm)
    {
        if (!TryParseHm(hm ?? "", out var t))
            return 0;
        return (t.TotalMinutes) / (24.0 * 60.0);
    }

    public static string FormatHours(decimal hours)
    {
        var totalMin = (int)Math.Round(hours * 60);
        var h = totalMin / 60;
        var m = totalMin % 60;
        return $"{h}:{m:D2}";
    }

    /// <summary>Horário de relógio (E–H) a partir de fração de dia do Excel.</summary>
    public static string? ExcelFractionToClockHm(double frac)
    {
        if (double.IsNaN(frac) || double.IsInfinity(frac) || frac < 0)
            return null;
        if (frac >= 1)
            frac %= 1;
        var totalMin = (int)Math.Round(frac * 24 * 60);
        var h = totalMin / 60;
        var m = totalMin % 60;
        return $"{h}:{m:D2}";
    }

    public static string FormatClock(TimeSpan time) => $"{time.Hours}:{time.Minutes:D2}";

    public static int CountDeliveredTasks(string? sharePointIds, IEnumerable<int> closedWiIds)
    {
        var set = new HashSet<int>(ParseWiIds(sharePointIds));
        foreach (var id in closedWiIds)
            set.Add(id);
        return set.Count;
    }

    public static DateOnly ClosedAtToLocalDate(string closedAtIso)
    {
        if (DateTimeOffset.TryParse(closedAtIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto))
        {
            var brazil = TimeZoneInfo.FindSystemTimeZoneById(
                OperatingSystem.IsWindows() ? "E. South America Standard Time" : "America/Sao_Paulo");
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(dto, brazil).DateTime);
        }
        return DateOnly.FromDateTime(DateTime.UtcNow);
    }

    public static IEnumerable<int> ParseWiIds(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            yield break;
        foreach (var part in Regex.Split(raw, @"[,\s;]+"))
        {
            var t = part.Trim();
            if (Regex.IsMatch(t, @"^\d{3,6}$") && int.TryParse(t, out var id))
                yield return id;
        }
    }
}