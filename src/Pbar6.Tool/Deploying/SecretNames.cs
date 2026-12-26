using Pbar6.Core.Problems;

namespace Pbar6.Tool.Deploying;

public static class SecretNames
{
    public const string Folder = "/secrets/";

    private const string EndOfSettingsWithFiles = "File";

    public static IReadOnlyList<string> FindIn(JsonObject settings)
    {
        var files = ListTexts(settings, "").Where(text => text.Setting.EndsWith(EndOfSettingsWithFiles, StringComparison.Ordinal) || text.Value.StartsWith(Folder, StringComparison.Ordinal)).ToList();
        var elsewhere = files.Where(file => !file.Value.StartsWith(Folder, StringComparison.Ordinal) || !file.Value[Folder.Length..].Contains('/')).ToList();
        if (elsewhere.Count > 0) throw new UserDecisionNeededException($"""
            A pod finds its files only as {Folder}NAME-OF-THE-SECRET/FILE. Correct these settings of the place. Nothing was started.
              {string.Join("\n  ", elsewhere.Select(file => $"{file.Setting} is {file.Value}"))}
            """);
        return files.Select(file => file.Value[Folder.Length..].Split('/')[0]).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    private static IEnumerable<(string Setting, string Value)> ListTexts(JsonNode? node, string setting) => node switch
    {
        JsonObject fields => fields.SelectMany(field => ListTexts(field.Value, setting.Length == 0 ? field.Key : $"{setting}.{field.Key}")),
        JsonArray items => items.SelectMany(item => ListTexts(item, setting)),
        JsonValue value when value.TryGetValue<string>(out var text) => [(setting, text)],
        _ => [],
    };
}
