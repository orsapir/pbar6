using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Workers;

public sealed class ChunkFeeder(RunInfo run, WorkerIdentity identity, IRunRepository runs, IChunkQueue queue, LeaseHolder leases, BatchGate gate, ExecutionSettings settings)
{
    private readonly SemaphoreSlim claiming = new(1);
    private readonly Queue<Chunk> ready = [];

    public async Task<Chunk?> TakeNext(CancellationToken cancellation)
    {
        await claiming.WaitAsync(cancellation);
        try
        {
            if (ready.Count <= gate.Limit / 2) await ClaimMore(gate.Limit, cancellation);
            return ready.TryDequeue(out var chunk) ? chunk : null;
        }
        finally
        {
            claiming.Release();
        }
    }

    private async Task ClaimMore(int count, CancellationToken cancellation)
    {
        var current = await runs.Get(run.Id, cancellation);
        if (!current.AcceptsWorkFrom(run.ScriptVersion)) return;
        var startedAt = leases.Now;
        foreach (var chunk in await queue.Claim(current, identity.Name, count, settings.Lease, cancellation))
        {
            leases.Hold(chunk, startedAt);
            ready.Enqueue(chunk);
        }
    }
}
