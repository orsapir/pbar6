using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Requests;

namespace Pbar6.Elasticsearch.Indices.Places;

public sealed class SamePlaceForAll(ElasticsearchClient client, string alias, string? indexForNewRecords) : IPlaceFinder
{
    public async Task<FoundPlace> Find(JsonObject document, IndexFamily family, CancellationToken cancellation)
    {
        var canRequireAlias = (await client.ReadFeatures(cancellation)).CanRequireAlias;
        if (indexForNewRecords is null)
            return family.Readable.Count == 1
                ? new FoundPlace(new PlaceForNewRecords(alias, family.Readable[0], canRequireAlias))
                : throw new UserDecisionNeededException($"{alias} stands for {family.Readable.Count} indices. Set 'names' with a 'dateField', or 'indexForNewRecords', to say where new records belong.");
        var realIndex = (await client.Get($"{indexForNewRecords}/_alias", cancellation)).Select(index => index.Key).Max(StringComparer.Ordinal)!;
        return new FoundPlace(new PlaceForNewRecords(indexForNewRecords, realIndex, canRequireAlias && realIndex != indexForNewRecords));
    }
}
