using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Workers;
using Pbar6.Core.Histories;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed class OldValueRestorer(ReflowScript script, ReadBackChecker checker, LeaseHolder leases, CurrentRun current, Backoff backoff, IExecutionObserver observer)
{
    private const int MostRounds = 50;

    public async Task<RecordCounts> Restore(Chunk chunk, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation)
    {
        var counts = new RecordCounts(Read: histories.Count);
        foreach (var group in histories.GroupBy(history => history.Target))
            counts += await RestoreTarget(chunk, script.Targets.Single(target => target.Name == group.Key), group.ToDictionary(history => history.Id), cancellation);
        return counts;
    }

    private async Task<RecordCounts> RestoreTarget(Chunk chunk, IRecordTarget target, Dictionary<string, RecordHistory> open, CancellationToken cancellation)
    {
        var counts = RecordCounts.None;
        for (var round = 1; open.Count > 0; round++)
        {
            if (round > MostRounds) throw new TransientProblemException($"{target.Name} did not accept {open.Count:N0} old values");
            if (round > 1) await backoff.Wait(round - 1, cancellation);

            var stored = await target.ReadByIds(open.Keys.ToList(), FieldSelection.WholeRecord, cancellation);
            var changes = open.Values.Select(history => PlanRestore(history, stored.GetValueOrDefault(history.Id))).OfType<RecordChange>().ToList();
            counts += ForgetRecordsWithNothingToRestore(open, changes);
            if (changes.Count == 0) break;

            leases.EnsureHeld(chunk);
            await observer.Reached(ExecutionPoint.BeforeWrite);
            var replies = await target.WriteUnchanged(changes, cancellation);
            await observer.Reached(ExecutionPoint.AfterWrite);
            foreach (var change in await FindVerifiedChanges(target, changes, replies, cancellation))
            {
                open.Remove(change.Id);
                counts += change.Kind == ChangeKind.Remove ? new RecordCounts(Removed: 1) : new RecordCounts(Written: 1);
            }
        }
        return counts;
    }

    private static RecordCounts ForgetRecordsWithNothingToRestore(Dictionary<string, RecordHistory> open, IReadOnlyList<RecordChange> changes)
    {
        var changing = changes.Select(change => change.Id).ToHashSet();
        var settled = open.Keys.Where(id => !changing.Contains(id)).ToList();
        foreach (var id in settled) open.Remove(id);
        return new RecordCounts(AlreadyRight: settled.Count);
    }

    private async Task<IReadOnlyList<RecordChange>> FindVerifiedChanges(IRecordTarget target, IReadOnlyList<RecordChange> changes, IReadOnlyList<WriteReply> replies, CancellationToken cancellation)
    {
        var writtenIds = replies.Where(reply => reply.Outcome == WriteOutcome.Written).Select(reply => reply.Id).ToHashSet();
        var written = changes.Where(change => writtenIds.Contains(change.Id)).ToList();
        var wrongIds = (await checker.FindDifferences(target, written, cancellation)).Select(difference => difference.RecordId).ToHashSet();
        return written.Where(change => !wrongIds.Contains(change.Id)).ToList();
    }

    private RecordChange? PlanRestore(RecordHistory history, StoredRecord? seen)
    {
        if (seen is null) return null;
        if (history.AddedByRun) return current.Info.MayDelete && history.StillHoldsWhatTheRunAdded(seen.Fields) ? RecordChange.Remove(seen) : null;

        var writtenByRun = history.Fields.Where(field => field.Value.WasPlanned(seen.Fields[field.Key]) && !field.Value.IsBackToBefore(seen.Fields, field.Key)).ToList();
        var oldValues = new JsonObject(writtenByRun.Where(field => field.Value.ExistedBeforeRun).Select(field => KeyValuePair.Create(field.Key, field.Value.ValueBeforeRun?.DeepClone())));
        var fieldsToDrop = writtenByRun.Where(field => !field.Value.ExistedBeforeRun).Select(field => field.Key).ToList();
        var change = RecordChange.Update(seen, oldValues, fieldsToDrop);
        return change.ChangesNothing ? null : change;
    }
}
