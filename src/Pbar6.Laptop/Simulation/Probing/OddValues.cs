namespace Pbar6.Laptop.Simulation.Probing;

public static class OddValues
{
    private const int LongTextLength = 5_000;

    public static IEnumerable<(string Name, JsonNode? Value)> For(JsonNode? usual)
    {
        yield return ("empty", null);
        switch (usual?.GetValueKind())
        {
            case JsonValueKind.Number:
                yield return ("zero", 0);
                yield return ("negative", -1);
                yield return ("very large", 9_000_000_000_000_000);
                break;
            case JsonValueKind.String when DateTimeOffset.TryParse(usual.GetValue<string>(), out _) && usual.GetValue<string>().Length > 9:
                yield return ("the year 1", "0001-01-01T00:00:00");
                yield return ("the year 9999", "9999-12-31T23:59:59");
                break;
            case JsonValueKind.String:
                yield return ("a text without letters", "");
                yield return ("only spaces", "   ");
                yield return ("a text in other alphabets", "שלום Übergröße 🎁 \"'\\;--");
                yield return ($"a text of {LongTextLength:N0} letters", new string('x', LongTextLength));
                break;
        }
    }
}
