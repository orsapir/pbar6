using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Tests.World.Faults;

public sealed class FailsFirstRead(IRecordTarget target) : IRecordTarget
{
    private int reads;

    public string Name => target.Name;

    public ITargetValueFormat ValueFormat => target.ValueFormat;

    public Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) =>
        Interlocked.Increment(ref reads) == 1 ? throw new TransientProblemException("no such index, because it was replaced a moment ago") : target.ReadByIds(ids, fields, cancellation);

    public Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation) => target.WriteUnchanged(changes, cancellation);
}
