using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Schemas.Fields;

public sealed class IndexFieldReader(ElasticsearchIndex index)
{
    public async Task<IReadOnlyList<IndexFields>> ReadKnown(IndexFamily family, CancellationToken cancellation)
    {
        var names = string.Join(',', family.NextByCurrent.Values.Distinct().Prepend(index.ReadAlias));
        var current = await index.Client.Get($"{names}/_mapping", cancellation);
        var settings = await index.Client.Get($"{names}/_settings/index.blocks.*", cancellation);
        return current.Where(entry => index.Schemas.Knows(entry.Key))
            .Select(entry => IndexFields.Read(entry.Key, index.Schemas.FindVersion(entry.Key), entry.Value!["mappings"] as JsonObject ?? [], settings[entry.Key]?["settings"]?["index"]?["blocks"])).ToList();
    }
}
