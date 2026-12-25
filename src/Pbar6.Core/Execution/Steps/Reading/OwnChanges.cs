using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution.Steps.Reading;

public sealed class OwnChanges(ReflowScript script)
{
    private readonly HashSet<string> targetsInSource = script.Targets.Where(target => target is ISourceBoundTarget).Select(target => target.Name).ToHashSet();

    public IReadOnlyList<SourceRecord> TakeOut(IReadOnlyList<SourceRecord> records, IReadOnlyList<RecordHistory> pastChanges)
    {
        var changesById = pastChanges.Where(history => !history.AddedByRun && targetsInSource.Contains(history.Target)).ToLookup(history => history.Id);
        return changesById.Count == 0 ? records : records.Select(record => changesById[record.Id].Aggregate(record, (current, history) => current with { Fields = history.ShowBeforeRun(current.Fields) })).ToList();
    }
}
