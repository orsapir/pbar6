using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution.Steps.Reading;

public sealed class ChunkReader(ReflowScript script, ExecutionSettings settings)
{
    public async Task<RecordBatch> ReadBatch(Chunk chunk, int records, CancellationToken cancellation)
    {
        if (chunk.OnlyIds is not null)
        {
            var ids = chunk.RemainingOnlyIds.Take(records).ToList();
            return new RecordBatch(ids, ids.Count == 0 ? [] : await script.Source.ReadByIds(ids, cancellation));
        }
        var next = await script.Source.ReadNext(chunk.RemainingRange, settings.LimitFor(records), cancellation);
        return new RecordBatch(next.Select(record => record.Id).ToList(), next);
    }

    public async Task<StepProgress?> PutNextRecordAside(Chunk chunk, CancellationToken cancellation)
    {
        var id = chunk.OnlyIds is null ? await script.Source.PeekNextId(chunk.RemainingRange, cancellation) : chunk.RemainingOnlyIds.FirstOrDefault();
        return id is null ? null : new StepProgress(id, new RecordCounts(Read: 1, PutAside: 1), [new AttentionItem(id, "it stopped the worker several times")], []);
    }
}
