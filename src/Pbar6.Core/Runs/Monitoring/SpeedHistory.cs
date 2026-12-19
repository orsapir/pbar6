namespace Pbar6.Core.Runs.Monitoring;

public sealed record SpeedHistory(int SecondsPerPoint, IReadOnlyList<SpeedPoint> Points)
{
    public static readonly SpeedHistory Empty = new(1, []);
}
