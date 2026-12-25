using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Sql.Tables;

public sealed class OtherTableTarget(string name, SqlRecordTarget table) : IRecordTarget, IInspectableFields
{
    public string Name => name;

    public ITargetValueFormat ValueFormat => table.ValueFormat;

    public Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) => table.ReadByIds(ids, fields, cancellation);

    public Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation) => table.WriteUnchanged(changes, cancellation);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) => table.InspectFields(usage, fields, cancellation);
}
