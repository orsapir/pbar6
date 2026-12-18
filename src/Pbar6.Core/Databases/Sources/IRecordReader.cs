using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Databases.Sources;

public interface IRecordReader
{
    Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation);
}
