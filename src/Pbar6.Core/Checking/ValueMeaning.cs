using System.Globalization;

namespace Pbar6.Core.Checking;

public static class ValueMeaning
{
    private const int ShortestTimeText = 19;
    private const int LongestTimeText = 35;
    private const int LongestShownText = 60;
    private const char ItemSeparator = '\u0001';
    private const char NameSeparator = '\u0002';

    public static bool Differs(JsonNode? left, JsonNode? right) => Of(left) != Of(right);

    public static string Show(JsonNode? value)
    {
        var text = value?.ToJsonString() ?? "empty";
        return text.Length > LongestShownText ? text[..(LongestShownText - 1)] + "…" : text;
    }

    private static string Of(JsonNode? value) => value?.GetValueKind() switch
    {
        null or JsonValueKind.Null => "empty",
        JsonValueKind.True => "yes",
        JsonValueKind.False => "no",
        JsonValueKind.Number => OfNumber(value.ToJsonString()),
        JsonValueKind.String => OfText(value.GetValue<string>()),
        JsonValueKind.Array => "list" + string.Concat(value.AsArray().Select(item => ItemSeparator + Of(item))),
        _ => "object" + string.Concat(value.AsObject().OrderBy(field => field.Key, StringComparer.Ordinal).Select(field => $"{ItemSeparator}{field.Key}{NameSeparator}{Of(field.Value)}")),
    };

    private static string OfNumber(string number) =>
        decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact)
            ? "number " + exact.ToString("0.############################", CultureInfo.InvariantCulture)
            : "number " + double.Parse(number, CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture);

    private static string OfText(string text) =>
        LooksLikeTime(text) && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            ? "time " + time.UtcTicks.ToString(CultureInfo.InvariantCulture)
            : "text " + text;

    private static bool LooksLikeTime(string text) => text.Length is >= ShortestTimeText and <= LongestTimeText && text[4] == '-' && text[7] == '-';
}
