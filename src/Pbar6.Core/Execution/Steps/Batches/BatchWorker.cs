using Pbar6.Core.Checking;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps.Reading;
using Pbar6.Core.Planning;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed class BatchWorker(
    ReflowScript script,
    ConsistentReader consistentReader,
    OwnChanges ownChanges,
    IHistoryRepository histories,
    ChangePlanner planner,
    GuardedWriter writer,
    ReadBackChecker checker,
    ChangeExamples examples,
    Backoff backoff,
    IExecutionObserver observer,
    ExecutionSettings settings)
{
    private const int WrongReadBacksBeforePuttingAside = 3;

    public async Task<StepProgress> Work(Chunk chunk, RecordBatch batch, CancellationToken cancellation)
    {
        var ledger = new BatchLedger(batch);
        var wrongReadBacks = new Dictionary<string, int>();
        var fruitlessRounds = 0;
        for (var round = 1; ledger.HasOpenRecords; round++)
        {
            if (round > 1) await backoff.Wait(round - 1, cancellation);
            var plan = await PlanOpenRecords(chunk, ledger, cancellation);
            SettleRecordsWithoutChanges(ledger, plan);
            if (!ledger.HasOpenRecords) break;

            var written = await writer.Write(chunk, plan, ledger.OpenIds, cancellation);
            foreach (var (id, reason) in written.RefusalReasons) ledger.PutAside(id, reason);
            await SettleVerifiedRecords(ledger, plan, written, wrongReadBacks, cancellation);
            if (!written.DatabaseWasBusy && ++fruitlessRounds >= settings.RoundsPerRecord) GiveUpOnOpenRecords(ledger);
        }
        return ledger.ToProgress();
    }

    private async Task<ChangePlan> PlanOpenRecords(Chunk chunk, BatchLedger ledger, CancellationToken cancellation)
    {
        var pastChanges = await histories.ReadByIds(chunk.RunId, ledger.OpenIds, cancellation);
        var view = await consistentReader.ReadTargetsBeforeSource(ledger.OpenIds, pastChanges, cancellation);
        ledger.ReplaceOpenRecords(view.SourceRecords);
        await observer.Reached(ExecutionPoint.RecordsRead);
        return planner.Plan(await script.Computation.Compute(ownChanges.TakeOut(view.SourceRecords, pastChanges), cancellation), view.Targets);
    }

    private static void SettleRecordsWithoutChanges(BatchLedger ledger, ChangePlan plan)
    {
        foreach (var (id, decision) in plan.Decisions)
        {
            if (decision.Verdict == Verdict.Failed) ledger.PutAside(id, decision.FailureReason!);
            else if (decision.Verdict != Verdict.NeedsChange) ledger.Settle(id, decision);
        }
    }

    private async Task SettleVerifiedRecords(BatchLedger ledger, ChangePlan plan, WriteRound written, Dictionary<string, int> wrongReadBacks, CancellationToken cancellation)
    {
        var verified = written.WrittenIds.ToHashSet();
        foreach (var target in script.Targets)
        {
            var changes = plan.ChangesFor(target.Name).Where(change => written.WrittenIds.Contains(change.Id)).ToList();
            foreach (var difference in (await checker.FindDifferences(target, changes, cancellation)).DistinctBy(difference => difference.RecordId))
            {
                verified.Remove(difference.RecordId);
                var times = wrongReadBacks[difference.RecordId] = wrongReadBacks.GetValueOrDefault(difference.RecordId) + 1;
                if (times >= WrongReadBacksBeforePuttingAside) ledger.PutAside(difference.RecordId, $"the database shows something other than was written. {difference}");
            }
        }
        examples.Show(plan, verified);
        foreach (var id in verified) ledger.Settle(id, plan.Decisions[id]);
    }

    private static void GiveUpOnOpenRecords(BatchLedger ledger)
    {
        foreach (var id in ledger.OpenIds) ledger.PutAside(id, "it changed every time it was about to be written");
    }
}
