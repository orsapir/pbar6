namespace Pbar6.TestData.Indices;

public static class NewSchema
{
    public const string Version = "v5";
    public const string OldVersion = "v4";

    public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Schemas =
        new Dictionary<string, IReadOnlyDictionary<string, string>> { [OldVersion] = new Dictionary<string, string>(), [Version] = new Dictionary<string, string> { ["country"] = "geo.country", ["kind"] = "channel" } };

    public static JsonObject Convert(JsonObject document)
    {
        var converted = (JsonObject)document.DeepClone();
        if (converted.Remove("country", out var country)) converted["geo"] = new JsonObject { ["country"] = country };
        if (converted.Remove("kind", out var kind)) converted["channel"] = kind;
        return converted;
    }
}
