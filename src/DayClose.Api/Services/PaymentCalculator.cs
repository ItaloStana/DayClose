namespace DayClose.Api.Services;

/// <summary>Regras oficiais NF (SharePoint P amarelo + 2º bug ADO).</summary>
public static class PaymentCalculator
{
    public record DayBucket(DateOnly? Date, bool IsYellow, decimal Hours, IReadOnlyList<int> Ids);

    public record MonthForecast(
        string TotalHoursText,
        string DoubledHoursText,
        string NormalHoursText,
        decimal ServicesValue,
        decimal NfTaxPercent,
        decimal NfTaxAmount,
        decimal FixedExpenses,
        decimal InvoiceGross,
        decimal InvoiceTotal,
        string NfText,
        IReadOnlyList<string> YellowDays,
        IReadOnlyList<BugHalfLine> HalfBugs);

    public record BugHalfLine(int WiId, decimal Hours, string Title, bool OnYellowDay);

    public static MonthForecast Calculate(
        IEnumerable<DayBucket> days,
        IReadOnlyDictionary<int, WiMeta> meta,
        decimal hourlyNormal,
        decimal fixedExpenses,
        decimal nfTaxPercent = 0)
    {
        var hourlyDouble = hourlyNormal * 2;
        var hourlyHalfYellow = hourlyNormal;
        var hourlyHalfNormal = hourlyNormal / 2;

        var yellowById = new Dictionary<int, decimal>();
        var normalById = new Dictionary<int, decimal>();
        decimal noIdYellow = 0, noIdNormal = 0;
        decimal hDobradasP = 0, hNormaisP = 0;
        var yellowDayLines = new List<string>();

        foreach (var d in days)
        {
            if (d.Hours <= 0)
                continue;
            if (d.IsYellow)
            {
                hDobradasP += d.Hours;
                yellowDayLines.Add(d.Date is { } dt
                    ? $"{dt:dd/MM}: {TimeHelpers.FormatHours(d.Hours)}"
                    : $"{TimeHelpers.FormatHours(d.Hours)} amarelo");
            }
            else
                hNormaisP += d.Hours;

            var ids = d.Ids.Distinct().ToList();
            if (ids.Count == 0)
            {
                if (d.IsYellow) noIdYellow += d.Hours;
                else noIdNormal += d.Hours;
                continue;
            }
            var each = d.Hours / ids.Count;
            var target = d.IsYellow ? yellowById : normalById;
            foreach (var id in ids)
                target[id] = target.GetValueOrDefault(id) + each;
        }

        var allIds = yellowById.Keys.Union(normalById.Keys).Distinct().ToList();
        var bugsByUs = BuildBugsByUs(allIds, meta);

        decimal valor = 0, hY = 0, hN = 0, hHalfY = 0, hHalfN = 0;
        var halfLines = new List<BugHalfLine>();

        void AddHours(decimal hrs, bool yellow, string tier, int? wiId = null)
        {
            if (tier == "half")
            {
                if (yellow)
                {
                    hHalfY += hrs;
                    valor += hrs * hourlyHalfYellow;
                }
                else
                {
                    hHalfN += hrs;
                    valor += hrs * hourlyHalfNormal;
                }
                if (wiId is int id && meta.TryGetValue(id, out var m))
                    halfLines.Add(new BugHalfLine(id, hrs, m.Title ?? "", yellow));
            }
            else
            {
                if (yellow)
                {
                    hY += hrs;
                    valor += hrs * hourlyDouble;
                }
                else
                {
                    hN += hrs;
                    valor += hrs * hourlyNormal;
                }
            }
        }

        foreach (var (id, hrs) in yellowById)
            AddHours(hrs, true, Tier(id, meta, bugsByUs), id);
        foreach (var (id, hrs) in normalById)
            AddHours(hrs, false, Tier(id, meta, bugsByUs), id);
        AddHours(noIdYellow, true, "full");
        AddHours(noIdNormal, false, "full");

        var totalH = hY + hN + hHalfY + hHalfN;
        var services = Math.Round(valor, 2);
        var pct = Math.Clamp(nfTaxPercent, 0, 100);
        var taxAmount = Math.Round(services * pct / 100m, 2);
        var bruto = Math.Round(services + fixedExpenses, 2);
        var nota = Math.Round(services - taxAmount + fixedExpenses, 2);
        var normText = TimeHelpers.FormatHours(hNormaisP + hN + hHalfN);
        var dobText = TimeHelpers.FormatHours(hDobradasP);
        var halfYText = TimeHelpers.FormatHours(hHalfY);
        var taxLine = pct > 0 ? $" − {pct:N2}% NF (R$ {taxAmount:N2})" : "";
        var nf =
            $"{normText} h normais + {dobText} h dobradas (sendo {halfYText} h a 50% — 2º bug) · serviços R$ {services:N2} + R$ {fixedExpenses:N2} ajuda de custo → bruto R$ {bruto:N2}{taxLine} → líquido R$ {nota:N2}";

        return new MonthForecast(
            TimeHelpers.FormatHours(totalH),
            dobText,
            normText,
            services,
            pct,
            taxAmount,
            fixedExpenses,
            bruto,
            nota,
            nf,
            yellowDayLines,
            halfLines);
    }

    public record WiMeta(string Type, string? Title, int? Parent, DateTimeOffset? Created);

    static string Tier(int id, IReadOnlyDictionary<int, WiMeta> meta, Dictionary<int, List<int>> bugsByUs)
    {
        if (!meta.TryGetValue(id, out var m) || !string.Equals(m.Type, "Bug", StringComparison.OrdinalIgnoreCase))
            return "full";
        if (m.Parent is int p && meta.TryGetValue(p, out var pm) &&
            string.Equals(pm.Type, "Bug", StringComparison.OrdinalIgnoreCase))
            return "half";
        var us = GetRootUs(id, meta);
        if (us is int usId && bugsByUs.TryGetValue(usId, out var list))
        {
            var idx = list.IndexOf(id);
            if (idx >= 1)
                return "half";
        }
        return "full";
    }

    static int? GetRootUs(int id, IReadOnlyDictionary<int, WiMeta> meta)
    {
        var cur = id;
        for (var g = 0; g < 8; g++)
        {
            if (!meta.TryGetValue(cur, out var m))
                return null;
            if (string.Equals(m.Type, "User Story", StringComparison.OrdinalIgnoreCase))
                return cur;
            if (m.Parent is not int p)
                return null;
            cur = p;
        }
        return null;
    }

    static Dictionary<int, List<int>> BuildBugsByUs(List<int> allIds, IReadOnlyDictionary<int, WiMeta> meta)
    {
        var bugsByUs = new Dictionary<int, List<int>>();
        foreach (var id in allIds)
        {
            if (!meta.TryGetValue(id, out var m) || !string.Equals(m.Type, "Bug", StringComparison.OrdinalIgnoreCase))
                continue;
            var us = GetRootUs(id, meta);
            if (us is null)
                continue;
            if (!bugsByUs.ContainsKey(us.Value))
                bugsByUs[us.Value] = [];
            bugsByUs[us.Value].Add(id);
        }
        foreach (var key in bugsByUs.Keys.ToList())
        {
            bugsByUs[key] = bugsByUs[key]
                .OrderBy(i => meta.TryGetValue(i, out var m) ? m.Created ?? DateTimeOffset.MinValue : DateTimeOffset.MinValue)
                .ThenBy(i => i)
                .ToList();
        }
        return bugsByUs;
    }
}