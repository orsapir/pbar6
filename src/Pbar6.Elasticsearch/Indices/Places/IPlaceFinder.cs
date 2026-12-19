namespace Pbar6.Elasticsearch.Indices.Places;

public interface IPlaceFinder
{
    Task<FoundPlace> Find(JsonObject document, IndexFamily family, CancellationToken cancellation);
}
