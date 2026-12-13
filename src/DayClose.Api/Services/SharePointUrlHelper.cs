using System.Text.RegularExpressions;

namespace DayClose.Api.Services;

public static class SharePointUrlHelper
{
    static readonly Regex MonthSheet = new(@"^\d{4}-\d{2}$", RegexOptions.Compiled);

    public static (string DownloadUrl, string ShareUrl) NormalizePair(string url)
    {
        var trimmed = url.Trim();
        if (string.IsNullOrEmpty(trimmed))
            throw new InvalidOperationException("Informe o link da planilha SharePoint.");

        string share;
        string download;
        if (trimmed.Contains(":x:", StringComparison.OrdinalIgnoreCase))
        {
            share = TrimQuery(trimmed);
            download = share.Contains("?")
                ? share + "&download=1"
                : share + (share.EndsWith('?') ? "download=1" : "?download=1");
            if (!download.Contains("download=1", StringComparison.OrdinalIgnoreCase))
                download += (download.Contains('?') ? "&" : "?") + "download=1";
        }
        else if (trimmed.Contains("download=1", StringComparison.OrdinalIgnoreCase))
        {
            download = trimmed;
            share = Regex.Replace(trimmed, @"[?&]download=1", "", RegexOptions.IgnoreCase).TrimEnd('?', '&');
        }
        else
        {
            share = trimmed;
            download = trimmed.Contains('?') ? $"{trimmed}&download=1" : $"{trimmed}?download=1";
        }

        return (download, share);
    }

    static string TrimQuery(string url)
    {
        var i = url.IndexOf('?');
        return i >= 0 ? url[..i] : url;
    }

    public static bool IsMonthSheet(string name) => MonthSheet.IsMatch(name);

    public static List<string> ParseSheetMonthsJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json);
            return list?.Where(IsMonthSheet).OrderByDescending(x => x).ToList() ?? [];
        }
        catch
        {
            return [];
        }
    }

    public static string SerializeSheetMonths(IEnumerable<string> months) =>
        System.Text.Json.JsonSerializer.Serialize(months.Where(IsMonthSheet).Distinct().OrderByDescending(x => x).ToList());
}