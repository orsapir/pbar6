using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Workers;
using Pbar6.Core.Histories;
using Pbar6.Core.Planning;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed class GuardedWriter(ReflowScript script, IHistoryRepository histories, LeaseHolder leases, CurrentRun current, IExecutionObserver observer)
{
    public async Task<WriteRound> Write(Chunk chunk, ChangePlan plan, IReadOnlyList<string> ids, CancellationToken cancellation)
    {
        leases.EnsureHeld(chunk);
        await histories.Save(chunk, SelectWhatMustBeKept(plan), cancellation);
        await observer.Reached(ExecutionPoint.HistorySaved);

        var writtenEverywhere = ids.ToHashSet();
        var refusalReasons = new Dictionary<string, string>();
        var databaseWasBusy = false;
        foreach (var target in script.Targets)
        {
            var changes = plan.ChangesFor(target.Name).Where(change => writtenEverywhere.Contains(change.Id)).ToList();
            if (changes.Count == 0) continue;
            leases.EnsureHeld(chunk);
            await observer.Reached(ExecutionPoint.BeforeWrite);
            foreach (var reply in (await target.WriteUnchanged(changes, cancellation)).Where(reply => reply.Outcome != WriteOutcome.Written))
            {
                writtenEverywhere.Remove(reply.Id);
                databaseWasBusy |= reply.Outcome == WriteOutcome.DatabaseBusy;
                if (reply.Outcome == WriteOutcome.Refused) refusalReasons[reply.Id] = $"{target.Name} refused it: {reply.Reason}";
            }
            await observer.Reached(ExecutionPoint.AfterWrite);
        }
        return new WriteRound(writtenEverywhere, refusalReasons, databaseWasBusy);
    }

    private IReadOnlyList<RecordHistory> SelectWhatMustBeKept(ChangePlan plan) => current.Info.KeepsOldValues ? plan.Histories : plan.Histories.Where(history => history.AddedByRun).ToList();
}
