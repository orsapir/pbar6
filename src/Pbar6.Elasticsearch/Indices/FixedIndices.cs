namespace Pbar6.Elasticsearch.Indices;

public sealed class FixedIndices(IReadOnlyList<string> indices) : IIndexFinder
{
    public string Address => string.Join(',', indices);

    public Task<IReadOnlyList<string>> FindIndices(CancellationToken cancellation) => Task.FromResult(indices);

    public Task<IReadOnlyList<string>> FindIndicesNow(CancellationToken cancellation) => FindIndices(cancellation);

    public void Forget()
    {
    }
}
