using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Histories;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps;

public sealed class SweepStep(ReflowScript script, IHistoryRepository histories, OldValueRestorer restorer) : IPhaseStep
{
    public IReadOnlyList<RunPhase> Phases { get; } = [RunPhase.SweepAfterWork, RunPhase.SweepAfterSecondPass];

    public Task<StepProgress?> SkipDangerousRecord(Chunk chunk, CancellationToken cancellation) => Execute(chunk, 1, cancellation);

    public async Task<StepProgress?> Execute(Chunk chunk, int records, CancellationToken cancellation)
    {
        var after = chunk.ReachedId is null ? null : HistoryPosition.Parse(chunk.ReachedId);
        var additions = await histories.ReadPage(chunk.RunId, after, true, records, cancellation);
        if (additions.Count == 0) return null;

        var existing = (await script.Source.ReadByIds(additions.Select(history => history.Id).Distinct().ToList(), cancellation)).Select(record => record.Id).ToHashSet();
        var additionsWithoutSource = additions.Where(history => !existing.Contains(history.Id)).ToList();
        var counts = await restorer.Restore(chunk, additionsWithoutSource, cancellation);
        return new StepProgress(additions[^1].Position.ToString(), new RecordCounts(Removed: counts.Removed), [], []);
    }
}
