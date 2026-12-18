namespace Pbar6.Core.Formats;

public sealed class FormatProfile
{
    public Dictionary<string, TargetFormats> Targets { get; set; } = [];

    public static FormatProfile FromJson(string json) => JsonSerializer.Deserialize<FormatProfile>(json)!;

    public string ToJson() => JsonSerializer.Serialize(this);

    public void Learn(string target, IEnumerable<JsonObject> records)
    {
        if (!Targets.TryGetValue(target, out var formats)) Targets[target] = formats = new TargetFormats();
        foreach (var record in records) formats.Learn(record);
    }
}
