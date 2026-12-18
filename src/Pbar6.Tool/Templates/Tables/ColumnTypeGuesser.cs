using System.Globalization;

namespace Pbar6.Tool.Templates.Tables;

public static class ColumnTypeGuesser
{
    public static string Guess(IReadOnlyCollection<object> values)
    {
        var known = values.Where(value => value is not DBNull).ToList();
        var type = known.Count == 0 ? "string" : GuessKnown(known);
        return known.Count < values.Count ? type + "?" : type;
    }

    private static string GuessKnown(IReadOnlyCollection<object> values)
    {
        if (values.All(value => value is DateTime || (value is string text && LooksLikeTime(text)))) return "DateTime";
        if (values.Any(value => value is string)) return "string";
        return values.All(value => value is long or int or short || (value is decimal number && decimal.Truncate(number) == number)) ? "long" : "decimal";
    }

    private static bool LooksLikeTime(string text) => text.Length >= 19 && text[4] == '-' && DateTime.TryParse(text, CultureInfo.InvariantCulture, out _);
}
