using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class NextIndexFollower(CurrentDocumentCopier copier, IndexSchemas schemas) : IWriteFollower
{
    public bool WritesToNextIndex => true;

    public Task AfterWrite(string index, IReadOnlyCollection<string> ids, IndexFamily family, CancellationToken cancellation) =>
        family.NextByCurrent.TryGetValue(index, out var nextIndex) && schemas.Knows(nextIndex) ? copier.Copy(ids, index, nextIndex, mayDelete: false, cancellation) : Task.CompletedTask;
}
