using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Databases.Targets;

public interface ITargetReader
{
    string Name { get; }

    Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation);
}
