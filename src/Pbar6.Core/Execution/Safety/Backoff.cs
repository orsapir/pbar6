namespace Pbar6.Core.Execution.Safety;

public sealed class Backoff(ExecutionSettings settings)
{
    private const double LongestPauseMilliseconds = 30_000;
    private const int MostDoublings = 10;

    public Task Wait(int attempt, CancellationToken cancellation)
    {
        var fullPause = Math.Min(LongestPauseMilliseconds, settings.FirstPause.TotalMilliseconds * Math.Pow(2, Math.Min(attempt - 1, MostDoublings)));
        var jitter = 0.5 + Random.Shared.NextDouble() / 2;
        return Task.Delay(TimeSpan.FromMilliseconds(fullPause * jitter), cancellation);
    }
}
