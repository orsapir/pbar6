using Microsoft.Extensions.Logging;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Workers;

public sealed class WorkerProcess(RunInfo run, WorkerIdentity identity, Heartbeat heartbeat, WorkerLane lane, IEnumerable<IRunCompanion> companions, IWorkerRegistry workers, ExecutionSettings settings, ILogger<WorkerProcess> logger)
{
    public async Task WorkUntilRunEnds(CancellationToken cancellation)
    {
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        using var details = logger.BeginScope(new Dictionary<string, object> { ["Run"] = run.Name, ["Worker"] = identity.Name });
        var accompanying = Task.CompletedTask;
        try
        {
            await heartbeat.BeatOnce(ending.Token);
            logger.LogDebug("{Worker} starts to work on {Run}", identity.Name, run.Name);
            accompanying = Task.WhenAll(companions.Select(companion => companion.Accompany(ending.Token)).Append(heartbeat.BeatUntilCancelled(ending.Token)));
            await Task.WhenAll(Enumerable.Range(0, settings.ParallelBatches).Select(number => Task.Run(() => RunLane(number, ending), CancellationToken.None)));
            await workers.Leave(run.Id, identity.Name, CancellationToken.None);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            logger.LogInformation("{Worker} was asked to stop and gives its work back", identity.Name);
            await workers.Leave(run.Id, identity.Name, CancellationToken.None);
        }
        finally
        {
            await ending.CancelAsync();
            await WaitForEndOf(accompanying);
        }
    }

    private async Task RunLane(int number, CancellationTokenSource ending)
    {
        try
        {
            await lane.WorkUntilRunEnds(number, ending.Token);
        }
        catch
        {
            await ending.CancelAsync();
            throw;
        }
    }

    private static async Task WaitForEndOf(Task accompanying)
    {
        try { await accompanying; }
        catch (OperationCanceledException) { }
    }
}
