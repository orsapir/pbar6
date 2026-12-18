using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Histories;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps;

public sealed class UndoStep(IHistoryRepository histories, OldValueRestorer restorer) : IPhaseStep
{
    public IReadOnlyList<RunPhase> Phases { get; } = [RunPhase.Undo];

    public Task<StepProgress?> SkipDangerousRecord(Chunk chunk, CancellationToken cancellation) => Execute(chunk, 1, cancellation);

    public async Task<StepProgress?> Execute(Chunk chunk, int records, CancellationToken cancellation)
    {
        var after = chunk.ReachedId is null ? null : HistoryPosition.Parse(chunk.ReachedId);
        var page = await histories.ReadPage(chunk.RunId, after, false, records, cancellation);
        return page.Count == 0 ? null : new StepProgress(page[^1].Position.ToString(), await restorer.Restore(chunk, page, cancellation), [], []);
    }
}
