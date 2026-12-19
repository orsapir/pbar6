using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Checking;

public sealed class RepairableRecordFinder(ReflowScript script, CurrentRun current)
{
    public async Task<IReadOnlySet<string>> FindRepairableIds(IReadOnlyCollection<Difference> differences, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation)
    {
        var historyByPosition = histories.ToDictionary(history => history.Position);
        var repairable = differences.Select(difference => difference.RecordId).ToHashSet();
        foreach (var group in differences.GroupBy(difference => difference.Target))
        {
            var target = script.Targets.Single(candidate => candidate.Name == group.Key);
            if (target is ISendOnlyTarget) continue;
            var ids = group.Select(difference => difference.RecordId).Distinct().ToList();
            var stored = await target.ReadByIds(ids, FieldSelection.WholeRecord, cancellation);
            repairable.ExceptWith(ids.Where(id => !stored.TryGetValue(id, out var record) || !IsSafeToRepair(record, historyByPosition.GetValueOrDefault(new HistoryPosition(group.Key, id)))));
        }
        return repairable;
    }

    private bool IsSafeToRepair(StoredRecord record, RecordHistory? history) => history is null
        ? !current.Info.KeepsOldValues
        : !history.AddedByRun && history.Fields.All(field => field.Value.IsBackToBefore(record.Fields, field.Key) || field.Value.WasPlanned(record.Fields[field.Key]));
}
