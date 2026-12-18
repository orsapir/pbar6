using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Execution.Steps.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Execution.Steps;

public sealed class WorkStep(ChunkReader reader, BatchWorker worker) : IPhaseStep
{
    public IReadOnlyList<RunPhase> Phases { get; } = [RunPhase.Work];

    public Task<StepProgress?> SkipDangerousRecord(Chunk chunk, CancellationToken cancellation) => reader.PutNextRecordAside(chunk, cancellation);

    public async Task<StepProgress?> Execute(Chunk chunk, int records, CancellationToken cancellation)
    {
        var batch = await reader.ReadBatch(chunk, records, cancellation);
        return batch.IsEmpty ? null : await worker.Work(chunk, batch, cancellation);
    }
}
