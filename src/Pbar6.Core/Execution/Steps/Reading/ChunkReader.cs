using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Records.Reading;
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
            return new RecordBatch(ids, ids.Count == 0 ? [] : await script.Source.ReadByIds(ids, cancellation), ids.LastOrDefault() ?? "");
        }
        var next = await script.Source.ReadNext(chunk.RemainingRange, settings.LimitFor(records), cancellation);
        return new RecordBatch(next.Select(record => record.Id).ToList(), next, next.LastOrDefault()?.Position ?? "");
    }

    public async Task<StepProgress?> PutNextRecordAside(Chunk chunk, CancellationToken cancellation)
    {
        var next = chunk.OnlyIds is null ? await script.Source.PeekNext(chunk.RemainingRange, cancellation) : NextRecord.At(chunk.RemainingOnlyIds.FirstOrDefault());
        return next is null ? null : new StepProgress(next.Position, new RecordCounts(Read: 1, PutAside: 1), [new AttentionItem(next.Id, "it stopped the worker several times")], []);
    }
}
