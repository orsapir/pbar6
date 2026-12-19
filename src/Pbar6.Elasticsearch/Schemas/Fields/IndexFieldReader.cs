using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Schemas.Fields;

public sealed class IndexFieldReader(ElasticsearchIndex index)
{
    public async Task<IReadOnlyList<IndexFields>> ReadKnown(IndexFamily family, CancellationToken cancellation)
    {
        var current = await index.Client.Get($"{string.Join(',', family.NextByCurrent.Values.Distinct().Prepend(index.ReadAlias))}/_mapping", cancellation);
        return current.Where(entry => index.Schemas.Knows(entry.Key)).Select(entry => IndexFields.Read(entry.Key, index.Schemas.FindVersion(entry.Key), entry.Value!["mappings"] as JsonObject ?? [])).ToList();
    }
}
