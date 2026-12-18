namespace Pbar6.Core.Formats;

public sealed class FieldFormats
{
    public SortedSet<string> Seen { get; set; } = [];
    public int RecordCount { get; set; }
    public string? Example { get; set; }

    private bool HasNeverBeenFilled => Seen.All(format => format == FormatClassifier.Empty);

    public void Learn(JsonNode? value)
    {
        Seen.Add(FormatClassifier.Describe(value));
        RecordCount++;
        if (value is not null) Example ??= FormatClassifier.Shorten(value);
    }

    public bool Allows(string format) =>
        HasNeverBeenFilled
        || Seen.Contains(format)
        || (format == FormatClassifier.NumberAsText && Seen.Contains(FormatClassifier.Text));
}
