using System.Globalization;

namespace Pbar6.Core.Values;

public static class JsonValues
{
    public static bool AreSame(JsonNode? left, JsonNode? right) => (left, right) switch
    {
        (null, null) => true,
        (null, _) or (_, null) => false,
        (JsonObject a, JsonObject b) => a.Count == b.Count && a.All(field => b.TryGetPropertyValue(field.Key, out var other) && AreSame(field.Value, other)),
        (JsonArray a, JsonArray b) => a.Count == b.Count && a.Zip(b).All(pair => AreSame(pair.First, pair.Second)),
        (JsonValue a, JsonValue b) when a.GetValueKind() == b.GetValueKind() => AreSameSimpleValues(a, b),
        _ => false,
    };

    private static bool AreSameSimpleValues(JsonValue left, JsonValue right)
    {
        if (left.GetValueKind() == JsonValueKind.String) return left.GetValue<string>() == right.GetValue<string>();
        var (leftText, rightText) = (left.ToJsonString(), right.ToJsonString());
        return leftText == rightText || (left.GetValueKind() == JsonValueKind.Number && AreSameNumbers(leftText, rightText));
    }

    private static bool AreSameNumbers(string left, string right) =>
        decimal.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out var leftNumber)
        && decimal.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out var rightNumber)
        && leftNumber == rightNumber;
}
