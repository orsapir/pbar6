using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Histories;
using Pbar6.Core.Planning;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution.Steps.Reading;

public sealed class ConsistentReader(ReflowScript script)
{
    public async Task<ConsistentView> ReadTargetsBeforeSource(IReadOnlyList<string> ids, IReadOnlyList<RecordHistory> pastChanges, CancellationToken cancellation)
    {
        var storedByTarget = new Dictionary<string, IReadOnlyDictionary<string, StoredRecord>>();
        foreach (var target in script.Targets.Where(target => target is not ISourceBoundTarget))
            storedByTarget[target.Name] = await target.ReadByIds(ids, SelectFields(target.Name, pastChanges), cancellation);

        var sourceRecords = await script.Source.ReadByIds(ids, cancellation);
        foreach (var target in script.Targets.OfType<ISourceBoundTarget>())
            storedByTarget[target.Name] = sourceRecords.ToDictionary(record => record.Id, record => record.AsStored());
        return new ConsistentView(sourceRecords, new TargetSnapshot(storedByTarget, pastChanges));
    }

    private FieldSelection SelectFields(string target, IReadOnlyList<RecordHistory> pastChanges)
    {
        var written = script.Computation.ListWrittenFields(target);
        if (script.MayAddRecords || written.Count == 0) return FieldSelection.WholeRecord;
        var changedBefore = pastChanges.Where(history => history.Target == target).SelectMany(history => history.Fields.Keys);
        return FieldSelection.Only(written.Concat(changedBefore));
    }
}
