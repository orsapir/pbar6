namespace Pbar6.MadeUp;

public sealed record Minute
{
    public long MinuteId { get; init; }

    public DateTime StartsAt { get; init; }
}
