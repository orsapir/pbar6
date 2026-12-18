using System.Text.Json.Serialization;

namespace Pbar6.Scripting.Variants;

public sealed record ScriptDescription(string Description, string Owner)
{
    public const string FileName = "script.json";

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Variants { get; init; }

    [JsonIgnore]
    public bool IsComplete => !string.IsNullOrWhiteSpace(Description) && !string.IsNullOrWhiteSpace(Owner);

    public static ScriptDescription? Load(string folder)
    {
        var path = Path.Combine(folder, FileName);
        return File.Exists(path) ? JsonSerializer.Deserialize<ScriptDescription>(File.ReadAllText(path), Format) : null;
    }

    public void Save(string folder) => File.WriteAllText(Path.Combine(folder, FileName), JsonSerializer.Serialize(this, Format) + "\n");
}
