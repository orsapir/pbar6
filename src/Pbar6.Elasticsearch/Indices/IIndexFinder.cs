namespace Pbar6.Elasticsearch.Indices;

public interface IIndexFinder
{
    Task<IReadOnlyList<string>> FindIndices(CancellationToken cancellation);

    Task<IReadOnlyList<string>> FindIndicesNow(CancellationToken cancellation);
}
