using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public interface IWriteFollower
{
    bool WritesToNextIndex { get; }

    Task AfterWrite(string index, IReadOnlyCollection<string> ids, IndexFamily family, CancellationToken cancellation);
}
