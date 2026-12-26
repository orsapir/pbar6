using Microsoft.Extensions.Logging;
using Pbar6.Core.Checking;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps.Batches;
using Pbar6.Core.Execution.Steps.Reading;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps;

public sealed class SecondPassStep(
    ReflowScript script,
    ChunkReader reader,
    OwnChanges ownChanges,
    IHistoryRepository histories,
    SecondPassChecker checker,
    RepairableRecordFinder repairableRecords,
    BatchWorker worker,
    Backoff backoff,
    ExecutionSettings settings,
    ILogger<SecondPassStep> logger) : IPhaseStep
{
    private const int MostExamples = 10;

    private int examples;

    public IReadOnlyList<RunPhase> Phases { get; } = [RunPhase.SecondPass];

    public Task<StepProgress?> SkipDangerousRecord(Chunk chunk, CancellationToken cancellation) => reader.PutNextRecordAside(chunk, cancellation);

    public async Task<StepProgress?> Execute(Chunk chunk, int records, CancellationToken cancellation)
    {
        var batch = await reader.ReadBatch(chunk, records, cancellation);
        if (batch.IsEmpty) return null;

        var failed = new Dictionary<string, AttentionItem>();
        var suspicious = batch.Records;
        IReadOnlyList<RecordHistory> pastChanges = [];
        IReadOnlyList<Difference> differences = [];
        for (var look = 1; look <= settings.LooksInSecondPass && suspicious.Count > 0; look++)
        {
            if (look > 1) suspicious = await ReadAgainAfterLiveUpdatesArrived(suspicious, look - 1, cancellation);
            pastChanges = await histories.ReadByIds(chunk.RunId, suspicious.Select(record => record.Id).ToList(), cancellation);
            var wishes = await script.Computation.Compute(ownChanges.TakeOut(suspicious, pastChanges), cancellation);
            foreach (var wish in wishes.OfType<FailedRecord>()) failed[wish.Id] = new AttentionItem(wish.Id, wish.Reason);
            differences = await checker.FindDifferences(wishes.Where(wish => wish is not FailedRecord).ToList(), pastChanges, cancellation);
            var differentIds = differences.Select(difference => difference.RecordId).ToHashSet();
            suspicious = suspicious.Where(record => differentIds.Contains(record.Id)).ToList();
        }
        var repaired = await WriteRepairableRecordsAgain(chunk, suspicious, differences, pastChanges, cancellation);
        var attention = failed.Values.Concat(Describe(suspicious.ExceptBy(repaired.Ids, record => record.Id), differences)).Concat(repaired.Attention).ToList();
        return ToProgress(batch, repaired.Written, attention);
    }

    private async Task<(IReadOnlySet<string> Ids, long Written, IReadOnlyList<AttentionItem> Attention)> WriteRepairableRecordsAgain(Chunk chunk, IReadOnlyList<SourceRecord> suspicious, IReadOnlyList<Difference> differences, IReadOnlyList<RecordHistory> pastChanges, CancellationToken cancellation)
    {
        if (suspicious.Count == 0) return (new HashSet<string>(), 0, []);
        var repairableIds = await repairableRecords.FindRepairableIds(differences, pastChanges, cancellation);
        var repairable = suspicious.Where(record => repairableIds.Contains(record.Id)).ToList();
        if (repairable.Count == 0) return (repairableIds, 0, []);
        ShowExamples(differences.Where(difference => repairableIds.Contains(difference.RecordId)));
        var progress = await worker.Work(chunk, new RecordBatch(repairable.Select(record => record.Id).ToList(), repairable, repairable[^1].Position), cancellation);
        return (repairableIds, progress.Counts.Written, progress.Attention);
    }

    private void ShowExamples(IEnumerable<Difference> repaired)
    {
        foreach (var difference in repaired.TakeWhile(_ => Interlocked.Increment(ref examples) <= MostExamples))
            logger.LogWarning("Written again in the second pass: record {Record}. {Difference}", difference.RecordId, difference);
    }

    private async Task<IReadOnlyList<SourceRecord>> ReadAgainAfterLiveUpdatesArrived(IReadOnlyList<SourceRecord> records, int attempt, CancellationToken cancellation)
    {
        await backoff.Wait(attempt, cancellation);
        return await script.Source.ReadByIds(records.Select(record => record.Id).ToList(), cancellation);
    }

    private static IEnumerable<AttentionItem> Describe(IEnumerable<SourceRecord> suspicious, IReadOnlyList<Difference> differences) =>
        suspicious.Select(record => new AttentionItem(record.Id, $"the second pass found a difference. {differences.First(difference => difference.RecordId == record.Id)}", KeepsEarlierReason: true));

    private static StepProgress ToProgress(RecordBatch batch, long written, IReadOnlyList<AttentionItem> attention) => new(
        batch.ReachedPosition,
        new RecordCounts(Read: batch.Ids.Count, Written: written, AlreadyRight: batch.Records.Count - written - attention.Count, GoneFromSource: batch.GoneFromSource, PutAside: attention.Count),
        attention,
        batch.Ids.Except(attention.Select(item => item.RecordId)).ToList()) { SolvesOnlyOpenItems = true };
}
