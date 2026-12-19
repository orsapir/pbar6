namespace Pbar6.Core.Records.Reading;

public sealed record TimeWindow(DateTimeOffset? From, DateTimeOffset? Until)
{
    public static readonly TimeWindow Everything = new(null, null);

    public bool IsEverything => From is null && Until is null;

    public static TimeWindow FromMilliseconds(long? from, long? until) => new(ToTime(from), ToTime(until));

    public bool Contains(DateTimeOffset moment) => !(moment < From) && !(moment >= Until);

    public bool Overlaps(TimeWindow other) => StartsBeforeEndOf(other) && other.StartsBeforeEndOf(this);

    public override string ToString() => (From, Until) switch
    {
        (null, null) => "all dates",
        ({ } from, null) => $"from {Show(from)}",
        (null, { } until) => $"before {Show(until)}",
        var (from, until) => $"from {Show(from!.Value)} until {Show(until!.Value)}",
    };

    private bool StartsBeforeEndOf(TimeWindow other) => From is not { } from || other.Until is not { } until || from < until;

    private static DateTimeOffset? ToTime(long? milliseconds) => milliseconds is { } known ? DateTimeOffset.FromUnixTimeMilliseconds(known) : null;

    private static string Show(DateTimeOffset time) => $"{time.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC";
}
