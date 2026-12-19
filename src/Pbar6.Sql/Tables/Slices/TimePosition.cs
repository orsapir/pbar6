using System.Globalization;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Sql.Tables.Slices;

public sealed record TimePosition(long Minute, string Id)
{
    public const long WithoutTime = 999_999_999_999;

    private const string Prefix = "time:";
    private const char Separator = '|';

    public static TimePosition Before(long minute) => new(minute, "");

    public static bool IsUsedBy(KeyRange range) => IsTime(range.AfterId) || IsTime(range.UpToId);

    public static TimePosition? Parse(string? text)
    {
        if (!IsTime(text)) return null;
        var separator = text!.IndexOf(Separator);
        return new TimePosition(long.Parse(text.AsSpan(Prefix.Length, separator - Prefix.Length), CultureInfo.InvariantCulture), text[(separator + 1)..]);
    }

    public override string ToString() => $"{Prefix}{Minute:D12}{Separator}{Id}";

    private static bool IsTime(string? text) => text?.StartsWith(Prefix, StringComparison.Ordinal) == true;
}
