using Pbar6.Core.Runs.Monitoring;

namespace Pbar6.Core.Storage.RunStorage;

public interface IRunMonitor
{
    Task<IReadOnlyList<StartedRun>> ListNewest(int count, CancellationToken cancellation);

    Task<StartedRun?> Find(long runId, CancellationToken cancellation);

    Task<IReadOnlyList<RunOverview>> Describe(IReadOnlyList<StartedRun> runs, TimeSpan seenWithin, CancellationToken cancellation);

    Task<IReadOnlyList<SeenWorker>> ListWorkers(long runId, CancellationToken cancellation);

    Task<SpeedHistory> ReadSpeed(long runId, int mostPoints, CancellationToken cancellation);
}
