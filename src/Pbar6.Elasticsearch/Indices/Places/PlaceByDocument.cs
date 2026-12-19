using Pbar6.Elasticsearch.Naming;

namespace Pbar6.Elasticsearch.Indices.Places;

public sealed class PlaceByDocument(IndexNaming naming, DocumentHomeFinder homes, string alias) : IPlaceFinder
{
    public Task<FoundPlace> Find(JsonObject document, IndexFamily family, CancellationToken cancellation)
    {
        var (home, problem) = homes.Find(document);
        if (home is null) return Task.FromResult(new FoundPlace(null, problem));
        var versions = family.Readable.Select(naming.FindVersion).Distinct().OrderDescending(SchemaVersionOrder.Instance);
        var index = versions.Select(home.NameFor).FirstOrDefault(family.Readable.Contains);
        return Task.FromResult(index is null
            ? new FoundPlace(null, $"it belongs to {home.NameFor("*")}, but {alias} has no such index")
            : new FoundPlace(new PlaceForNewRecords(index, index, false)));
    }
}
