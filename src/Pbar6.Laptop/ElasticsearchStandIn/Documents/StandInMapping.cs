namespace Pbar6.Laptop.ElasticsearchStandIn.Documents;

public sealed class StandInMapping
{
    private const string FieldsOfObject = "properties";

    private JsonObject mapping = new() { [FieldsOfObject] = new JsonObject() };

    public JsonObject Describe() => (JsonObject)mapping.DeepClone();

    public void Declare(JsonObject declared) => mapping = (JsonObject)declared.DeepClone();

    public void Learn(JsonObject document) => Learn(document, mapping);

    private static void Learn(JsonObject fields, JsonObject mapping)
    {
        if (mapping[FieldsOfObject] is not JsonObject known) mapping[FieldsOfObject] = known = [];
        foreach (var (name, value) in fields)
        {
            if (value is null or JsonArray) continue;
            if (!known.ContainsKey(name)) known[name] = value is JsonObject ? new JsonObject() : new JsonObject { ["type"] = FindType(value) };
            if (value is JsonObject child) Learn(child, (JsonObject)known[name]!);
        }
    }

    private static string FindType(JsonNode value) => value.GetValueKind() switch
    {
        JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValueKind.Number => value.ToJsonString().Contains('.') ? "double" : "long",
        _ => "keyword",
    };
}
