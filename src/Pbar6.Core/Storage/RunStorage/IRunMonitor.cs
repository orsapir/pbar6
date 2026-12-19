using Pbar6.Core.Runs.Monitoring;

namespace Pbar6.Core.Storage.RunStorage;

public interface IRunMonitor
{
    Task<IReadOnlyList<RunOverview>> ListNewest(int count, TimeSpan seenWithin, CancellationToken cancellation);

    Task<RunOverview?> Find(long runId, TimeSpan seenWithin, CancellationToken cancellation);

    Task<IReadOnlyList<SeenWorker>> ListWorkers(long runId, CancellationToken cancellation);

    Task<SpeedHistory> ReadSpeed(long runId, int mostPoints, CancellationToken cancellation);
}
