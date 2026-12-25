namespace Pbar6.Hermetic.Checking.Chains;

public static class DocumentFields
{
    public static JsonObject Flatten(JsonObject document) => new(List(document, "").Select(field => KeyValuePair.Create(field.Name, field.Value?.DeepClone())));

    private static IEnumerable<(string Name, JsonNode? Value)> List(JsonObject document, string path) =>
        document.SelectMany(field => field.Value is JsonObject inner ? List(inner, $"{path}{field.Key}.") : [($"{path}{field.Key}", field.Value)]);
}
