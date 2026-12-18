using System.Diagnostics;

namespace Pbar6.Core.Execution.Tuning;

public sealed class SpeedLimiter(double? recordsPerSecondInTotal)
{
    private static readonly TimeSpan PauseCheckInterval = TimeSpan.FromMilliseconds(500);

    private readonly Lock synchronization = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double? total = recordsPerSecondInTotal;
    private int processes = 1;
    private double nextFreeSecond;

    public void ShareWith(int liveProcesses)
    {
        lock (synchronization) processes = Math.Max(1, liveProcesses);
    }

    public void ChangeTotal(double recordsPerSecond)
    {
        lock (synchronization) total = recordsPerSecond;
    }

    public async Task WaitFor(long records, CancellationToken cancellation)
    {
        while (ReadOwnShare() is 0) await Task.Delay(PauseCheckInterval, cancellation);
        if (ReserveTime(records) is { } wait) await Task.Delay(wait, cancellation);
    }

    private double? ReadOwnShare()
    {
        lock (synchronization) return total / processes;
    }

    private TimeSpan? ReserveTime(long records)
    {
        lock (synchronization)
        {
            if (total is not > 0) return null;
            var now = clock.Elapsed.TotalSeconds;
            nextFreeSecond = Math.Max(now, nextFreeSecond) + records * processes / total.Value;
            return TimeSpan.FromSeconds(nextFreeSecond - now);
        }
    }
}
