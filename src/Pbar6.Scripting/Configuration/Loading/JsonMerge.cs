namespace Pbar6.Scripting.Configuration.Loading;

public static class JsonMerge
{
    public static JsonObject Merge(JsonObject lower, JsonObject upper)
    {
        var merged = (JsonObject)lower.DeepClone();
        foreach (var (name, value) in upper)
            merged[name] = value is JsonObject upperChild && merged[name] is JsonObject lowerChild ? Merge(lowerChild, upperChild) : value?.DeepClone();
        return merged;
    }
}
