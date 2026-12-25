using Pbar6.Core.Checking;

namespace Pbar6.Scripting.Computation.Copying;

public static class ExactCopy
{
    public static string? FindLoss(JsonNode? original, JsonNode? copy) => FindLoss(original, copy, "");

    private static string? FindLoss(JsonNode? original, JsonNode? copy, string path) => (original, copy) switch
    {
        (JsonObject from, JsonObject to) => from.Select(field => to.ContainsKey(field.Key) ? FindLoss(field.Value, to[field.Key], Extend(path, field.Key)) : $"{Extend(path, field.Key)} would be lost").FirstOrDefault(loss => loss is not null),
        (JsonArray from, JsonArray to) when from.Count == to.Count => from.Zip(to, (item, copied) => FindLoss(item, copied, path)).FirstOrDefault(loss => loss is not null),
        _ => ValueMeaning.Differs(original, copy) ? $"{path} would change from {ValueMeaning.Show(original)} to {ValueMeaning.Show(copy)}" : null,
    };

    private static string Extend(string path, string name) => path.Length == 0 ? name : $"{path}.{name}";
}
