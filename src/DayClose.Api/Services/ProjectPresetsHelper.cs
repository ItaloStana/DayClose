using System.Text.Json;
using DayClose.Api.Data;

namespace DayClose.Api.Services;

public static class ProjectPresetsHelper
{
    static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static List<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return ["Implantação"];
        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json, JsonOpts);
            return list?.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList()
                   ?? ["Implantação"];
        }
        catch
        {
            return ["Implantação"];
        }
    }

    public static string Serialize(IEnumerable<string> presets) =>
        JsonSerializer.Serialize(presets.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToList(), JsonOpts);

    public static string ResolveProject(WorkDay day, AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(day.ProjectName))
            return day.ProjectName.Trim();
        var presets = Parse(settings.ProjectPresetsJson);
        if (presets.Count > 0)
            return presets[0];
        return settings.DefaultProject;
    }
}