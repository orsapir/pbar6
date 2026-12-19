using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Workers;

public sealed class Heartbeat(
    RunInfo run,
    WorkerIdentity identity,
    IWorkerRegistry workers,
    IRunRepository runs,
    LeaseHolder leases,
    SpeedLimiter speedLimiter,
    RunSignal signal,
    IExecutionObserver observer,
    ExecutionSettings settings)
{
    public async Task BeatUntilCancelled(CancellationToken cancellation)
    {
        while (true)
        {
            await Task.Delay(settings.HeartbeatInterval, cancellation);
            try { await BeatOnce(cancellation); }
            catch (Exception problem) when (RetryPolicy.IsTransient(problem)) { }
        }
    }

    public async Task BeatOnce(CancellationToken cancellation)
    {
        await observer.Reached(ExecutionPoint.Heartbeat);
        var startedAt = leases.Now;
        var heldChunks = leases.HeldChunks;
        leases.Refresh(heldChunks, await workers.RenewLeases(run.Id, identity.Name, heldChunks, settings.Lease, cancellation), startedAt);
        speedLimiter.ShareWith(await workers.CountSharingSpeed(run.Id, settings.Lease, cancellation));
        if (!(await runs.Get(run.Id, cancellation)).AcceptsWorkFrom(run.ScriptVersion)) signal.RequestStop();
    }
}
