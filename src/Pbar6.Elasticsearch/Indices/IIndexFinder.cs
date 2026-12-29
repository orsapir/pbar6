namespace Pbar6.Elasticsearch.Indices;

public interface IIndexFinder
{
    string Address { get; }

    Task<IReadOnlyList<string>> FindIndices(CancellationToken cancellation);

    Task<IReadOnlyList<string>> FindIndicesNow(CancellationToken cancellation);

    void Forget();
}
