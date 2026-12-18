using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class NoFollower : IWriteFollower
{
    public bool WritesToNextIndex => false;

    public Task AfterWrite(string index, IReadOnlyCollection<string> ids, IndexFamily family, CancellationToken cancellation) => Task.CompletedTask;
}
