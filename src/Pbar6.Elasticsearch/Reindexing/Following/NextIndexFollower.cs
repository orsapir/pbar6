using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class NextIndexFollower(CurrentDocumentCopier copier) : IWriteFollower
{
    public bool WritesToNextIndex => true;

    public Task AfterWrite(string index, IReadOnlyCollection<string> ids, IndexFamily family, CancellationToken cancellation) =>
        family.NextByCurrent.TryGetValue(index, out var nextIndex) ? copier.Copy(ids, index, nextIndex, cancellation) : Task.CompletedTask;
}
