namespace Pbar6.Core.Formats;

public sealed class TargetFormats
{
    public int RecordCount { get; set; }
    public Dictionary<string, FieldFormats> Fields { get; set; } = [];

    public IEnumerable<string> FieldsInEveryRecord => Fields.Where(entry => entry.Value.RecordCount == RecordCount).Select(entry => entry.Key);

    public void Learn(JsonObject record)
    {
        RecordCount++;
        foreach (var (name, value) in record)
        {
            if (!Fields.TryGetValue(name, out var field)) Fields[name] = field = new FieldFormats();
            field.Learn(value);
        }
    }
}
