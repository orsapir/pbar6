using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Histories;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps;

public sealed class SweepStep(ReflowScript script, IHistoryRepository histories, OldValueRestorer restorer, CurrentRun current) : IPhaseStep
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
        var reached = additions[^1].Position.ToString();
        if (!current.Info.MayDelete) return await ReportLeftovers(additionsWithoutSource, reached, cancellation);
        var counts = await restorer.Restore(chunk, additionsWithoutSource, cancellation);
        return new StepProgress(reached, new RecordCounts(Removed: counts.Removed), [], []);
    }

    private async Task<StepProgress> ReportLeftovers(IReadOnlyList<RecordHistory> additions, string reached, CancellationToken cancellation)
    {
        var leftovers = await FindLeftovers(additions, cancellation);
        return new StepProgress(reached, RecordCounts.None, leftovers, additions.Select(history => history.Id).Except(leftovers.Select(item => item.RecordId)).ToList()) { SolvesOnlyOpenItems = true };
    }

    private async Task<IReadOnlyList<AttentionItem>> FindLeftovers(IReadOnlyList<RecordHistory> additions, CancellationToken cancellation)
    {
        var leftovers = new List<RecordHistory>();
        foreach (var group in additions.GroupBy(history => history.Target))
        {
            var stored = await script.Targets.Single(target => target.Name == group.Key).ReadByIds(group.Select(history => history.Id).ToList(), FieldSelection.WholeRecord, cancellation);
            leftovers.AddRange(group.Where(history => stored.TryGetValue(history.Id, out var record) && history.StillHoldsWhatTheRunAdded(record.Fields)));
        }
        return leftovers.GroupBy(history => history.Id).Select(record => new AttentionItem(record.Key, DeletePermission.ExplainLeftover(string.Join(" and ", record.Select(history => history.Target)), isGoneFromSource: true))).ToList();
    }
}
