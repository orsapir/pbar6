using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Laptop.Simulation.Memory;

public class MemoryTarget(string name, MemoryRecords records, ITargetValueFormat valueFormat) : IRecordTarget
{
    public string Name => name;

    public ITargetValueFormat ValueFormat => valueFormat;

    public static IRecordTarget CreateLike(IRecordTarget target, MemoryRecords records, IReadOnlyList<JsonObject> examples) => target switch
    {
        ISourceBoundTarget => new MemorySourceTarget(target.Name, records, target.ValueFormat),
        ISendOnlyTarget => new SendOnlyTarget(new MemoryTopic(target.Name, records, target.ValueFormat, examples)),
        _ => new MemoryTarget(target.Name, records, target.ValueFormat),
    };

    public Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyDictionary<string, StoredRecord>>((from id in ids let record = records.Find(id) where record is not null select new StoredRecord(id, record.Value.Fields, record.Value.Version)).ToDictionary(record => record.Id));

    public Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<WriteReply>>(changes.Select(change => new WriteReply(change.Id, TryWrite(change) ? WriteOutcome.Written : WriteOutcome.ChangedBySomeoneElse)).ToList());

    private bool TryWrite(RecordChange change)
    {
        if (change.Kind == ChangeKind.Add) return records.TryPut(change.Id, change.NewValues, null);
        var version = (long)change.Seen!.ChangeMarker;
        if (change.Kind == ChangeKind.Remove) return records.TryRemove(change.Id, version);
        if (records.Find(change.Id) is not { } current || current.Version != version) return false;
        foreach (var field in change.FieldsToDrop) current.Fields.Remove(field);
        foreach (var (field, value) in change.NewValues) current.Fields[field] = value?.DeepClone();
        return records.TryPut(change.Id, current.Fields, version);
    }
}
