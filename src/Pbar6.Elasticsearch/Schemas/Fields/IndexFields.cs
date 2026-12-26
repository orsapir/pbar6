using Pbar6.Core.Databases.Fields;

namespace Pbar6.Elasticsearch.Schemas.Fields;

public sealed record IndexFields(string Index, string? Version, bool RefusesNewFields, bool ListsAllFields, bool IsReadOnly, IReadOnlyDictionary<string, string> TypeByPath)
{
    private const string ObjectType = "object";

    private static readonly string[] BlocksAgainstWriting = ["write", "read_only", "read_only_allow_delete"];

    public static IndexFields Read(string index, string? version, JsonObject mappings, JsonNode? blocks)
    {
        var newFields = mappings["dynamic"]?.ToString() ?? "true";
        var types = new Dictionary<string, string>();
        Collect(mappings, "", types);
        return new IndexFields(index, version, newFields == "strict", newFields is "true" or "strict", BlocksAgainstWriting.Any(name => blocks?[name]?.ToString() == "true"), types);
    }

    public bool Has(string path) => TypeByPath.ContainsKey(path);

    public bool IsObject(string path) => TypeByPath.GetValueOrDefault(path) == ObjectType;

    public FieldKind FindKind(string path) => TypeByPath.GetValueOrDefault(path) switch
    {
        "text" or "keyword" or "wildcard" or "constant_keyword" or "match_only_text" => FieldKind.Text,
        "long" or "integer" or "short" or "byte" or "double" or "float" or "half_float" or "scaled_float" or "unsigned_long" => FieldKind.Number,
        "date" or "date_nanos" => FieldKind.Time,
        "boolean" => FieldKind.YesNo,
        _ => FieldKind.Unknown,
    };

    private static void Collect(JsonObject mapping, string parentPath, Dictionary<string, string> types)
    {
        if (mapping["properties"] is not JsonObject properties) return;
        foreach (var (name, description) in properties)
        {
            var field = description!.AsObject();
            types[parentPath + name] = field["type"]?.GetValue<string>() ?? ObjectType;
            Collect(field, $"{parentPath}{name}.", types);
        }
    }
}
