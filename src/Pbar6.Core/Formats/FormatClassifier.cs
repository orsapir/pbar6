using System.Text.RegularExpressions;

namespace Pbar6.Core.Formats;

public static partial class FormatClassifier
{
    public const string Empty = "empty";
    public const string Text = "text";
    public const string NumberAsText = "number as text";

    private const int LongestTimeText = 40;
    private const int DateLength = 10;
    private const int ShortLength = 30;

    public static string Describe(JsonNode? value) => value switch
    {
        null => Empty,
        JsonArray => "list",
        JsonObject => "object",
        _ => value.GetValueKind() switch
        {
            JsonValueKind.True or JsonValueKind.False => "yes/no",
            JsonValueKind.Number => DescribeNumber(value.ToJsonString()),
            _ => DescribeText(value.GetValue<string>()),
        },
    };

    public static string Shorten(JsonNode? value)
    {
        var text = value?.ToJsonString() ?? Empty;
        return text.Length > ShortLength ? text[..(ShortLength - 1)] + "…" : text;
    }

    private static string DescribeNumber(string number) => number.IndexOfAny(['.', 'e', 'E']) >= 0 ? "number with decimals" : "whole number";

    private static string DescribeText(string text)
    {
        if (text.Length is 0 or > LongestTimeText) return Text;
        var time = TimePattern().Match(text);
        if (!time.Success) return NumberPattern().IsMatch(text) ? NumberAsText : Text;
        return text.Length == DateLength ? "date as text" : DescribeTime(time);
    }

    private static string DescribeTime(Match time)
    {
        var separator = time.Groups["separator"].Value == " " ? "space, " : "";
        var decimals = time.Groups["fraction"].Length;
        var zone = time.Groups["zone"] switch { { Success: false } => "no zone", { Value: "Z" } => "Z", _ => "offset" };
        return $"time as text, {separator}{decimals} decimals, {zone}";
    }

    [GeneratedRegex(@"^\d{4}-\d\d-\d\d(?:(?<separator>[T ])\d\d:\d\d:\d\d(?:\.(?<fraction>\d+))?(?<zone>Z|[+-]\d\d:\d\d)?)?$")]
    private static partial Regex TimePattern();

    [GeneratedRegex(@"^-?\d+(\.\d+)?$")]
    private static partial Regex NumberPattern();
}
