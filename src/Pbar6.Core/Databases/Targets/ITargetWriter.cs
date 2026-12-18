using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Databases.Targets;

public interface ITargetWriter
{
    Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation);
}
