using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;

namespace Pbar6.Core.Execution.Workers;

public sealed class WorkerLane(
    RunInfo run,
    ChunkFeeder feeder,
    ChunkProcessor processor,
    PhaseAdvancer advancer,
    IRunRepository runs,
    LeaseHolder leases,
    BatchGate gate,
    RunSignal signal,
    RetryPolicy retry,
    ExecutionSettings settings,
    ILogger<WorkerLane> logger)
{
    public async Task WorkUntilRunEnds(int laneNumber, CancellationToken cancellation)
    {
        while (signal.MayContinue)
        {
            cancellation.ThrowIfCancellationRequested();
            if (laneNumber >= gate.Limit) await Task.Delay(settings.PollInterval, cancellation);
            else await WorkOnNextChunk(cancellation);
        }
    }

    private async Task WorkOnNextChunk(CancellationToken cancellation)
    {
        var chunk = await retry.Run(() => feeder.TakeNext(cancellation), cancellation);
        if (chunk is null)
        {
            await WaitForMoreWork(cancellation);
            return;
        }
        try
        {
            await processor.Process(chunk, cancellation);
        }
        catch (ChunkLostException)
        {
            logger.LogWarning("Chunk {Chunk} was lost, because its lease ran out. Another worker takes it", chunk.Number);
            leases.Release(chunk);
        }
    }

    private async Task WaitForMoreWork(CancellationToken cancellation)
    {
        var current = await retry.Run(() => runs.Get(run.Id, cancellation), cancellation);
        if (!current.AcceptsWorkFrom(run.ScriptVersion)) signal.RequestStop();
        else if (!await retry.Run(() => advancer.TryAdvance(current, cancellation), cancellation)) await Task.Delay(settings.PollInterval, cancellation);
    }
}
