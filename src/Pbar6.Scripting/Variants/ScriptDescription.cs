using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization;

namespace Pbar6.Scripting.Variants;

public sealed record ScriptDescription(string Description, string Owner)
{
    public const string FileName = "script.json";

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? Variants { get; init; }

    [JsonIgnore]
    public bool IsComplete => !string.IsNullOrWhiteSpace(Description) && !string.IsNullOrWhiteSpace(Owner);

    public static ScriptDescription? Load(string folder) => Read(Path.Combine(folder, FileName));

    public static ScriptDescription? LoadOfRunningProgram() => Read(Path.Combine(AppContext.BaseDirectory, $"{Assembly.GetEntryAssembly()!.GetName().Name}.{FileName}"));

    private static ScriptDescription? Read(string path) => File.Exists(path) ? JsonSerializer.Deserialize<ScriptDescription>(File.ReadAllText(path), Format) : null;

    public string ToJson() => JsonSerializer.Serialize(this, Format) + "\n";
}
