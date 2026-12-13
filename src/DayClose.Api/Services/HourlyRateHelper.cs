using System.Text.Json;
using DayClose.Api.Data;

namespace DayClose.Api.Services;

public static class HourlyRateHelper
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public record Entry(string EffectiveFrom, decimal Rate);

    public static List<Entry> Parse(AppSettings settings) =>
        ParseJson(settings.HourlyRateHistoryJson, settings.HourlyRateNormal);

    public static List<Entry> ParseWorkbook(SharePointWorkbook workbook, AppSettings settings)
    {
        var fallback = workbook.HourlyRateNormal > 0 ? workbook.HourlyRateNormal : settings.HourlyRateNormal;
        if (!string.IsNullOrWhiteSpace(workbook.HourlyRateHistoryJson) && workbook.HourlyRateHistoryJson != "[]")
            return ParseJson(workbook.HourlyRateHistoryJson, fallback);
        return Parse(settings);
    }

    public static decimal FallbackRate(SharePointWorkbook workbook, AppSettings settings) =>
        workbook.HourlyRateNormal > 0 ? workbook.HourlyRateNormal : settings.HourlyRateNormal;

    static List<Entry> ParseJson(string? json, decimal fallback)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "[]")
            return [new Entry("2000-01", fallback)];
        try
        {
            var raw = JsonSerializer.Deserialize<List<EntryDto>>(json, JsonOpts);
            if (raw is null || raw.Count == 0)
                return [new Entry("2000-01", fallback)];
            return Normalize(raw.Select(e => new Entry(e.EffectiveFrom, e.Rate)).ToList(), fallback);
        }
        catch
        {
            return [new Entry("2000-01", fallback)];
        }
    }

    public static string Serialize(IEnumerable<Entry> entries) =>
        JsonSerializer.Serialize(entries.Select(e => new EntryDto(e.EffectiveFrom, e.Rate)).ToList(), JsonOpts);

    public static List<Entry> Normalize(List<Entry> entries, decimal fallback)
    {
        var clean = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.EffectiveFrom) && e.Rate > 0)
            .GroupBy(e => e.EffectiveFrom.Trim())
            .Select(g => g.Last())
            .OrderBy(e => e.EffectiveFrom, StringComparer.Ordinal)
            .ToList();
        return clean.Count > 0 ? clean : [new Entry("2000-01", fallback)];
    }

    public static decimal RateForYearMonth(IReadOnlyList<Entry> history, string yearMonth, decimal fallback)
    {
        if (history.Count == 0)
            return fallback;
        var hit = history
            .Where(e => string.CompareOrdinal(e.EffectiveFrom, yearMonth) <= 0)
            .MaxBy(e => e.EffectiveFrom, StringComparer.Ordinal);
        return hit?.Rate ?? fallback;
    }

    public static decimal LatestRate(IReadOnlyList<Entry> history, decimal fallback) =>
        history.Count == 0
            ? fallback
            : history.MaxBy(e => e.EffectiveFrom, StringComparer.Ordinal)!.Rate;

    /// <summary>Reajuste a partir do mês informado ou do mês seguinte.</summary>
    public static string EffectiveFromReference(string referenceYearMonth, bool applyThisMonth)
    {
        if (!IsYearMonth(referenceYearMonth))
            throw new InvalidOperationException("Mês inválido. Use formato yyyy-MM.");
        if (applyThisMonth)
            return referenceYearMonth;
        var (y, m) = ParseYm(referenceYearMonth);
        var next = new DateOnly(y, m, 1).AddMonths(1);
        return $"{next.Year:D4}-{next.Month:D2}";
    }

    public static void ApplyHistory(AppSettings settings, List<Entry> history)
    {
        history = Normalize(history, settings.HourlyRateNormal);
        settings.HourlyRateHistoryJson = Serialize(history);
        settings.HourlyRateNormal = LatestRate(history, settings.HourlyRateNormal);
    }

    public static void ApplyWorkbookHistory(SharePointWorkbook workbook, AppSettings settings, List<Entry> history)
    {
        var fallback = FallbackRate(workbook, settings);
        history = Normalize(history, fallback);
        workbook.HourlyRateHistoryJson = Serialize(history);
        workbook.HourlyRateNormal = LatestRate(history, fallback);
        workbook.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public static bool IsYearMonth(string ym) =>
        ym.Length == 7 && ym[4] == '-' && int.TryParse(ym[..4], out var y) && int.TryParse(ym[5..], out var m) && m is >= 1 and <= 12;

    static (int year, int month) ParseYm(string ym)
    {
        var parts = ym.Split('-');
        return (int.Parse(parts[0]), int.Parse(parts[1]));
    }

    record EntryDto(string EffectiveFrom, decimal Rate);
}