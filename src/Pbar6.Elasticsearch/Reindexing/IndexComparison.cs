using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Reindexing;

public sealed class IndexComparison(ElasticsearchClient client, IndexSchemas schemas, SortField idField, TimeSpan timeForWritesToArrive)
{
    private const int MostPasses = 10;

    private static readonly BatchLimit PageSize = new(1_000, 16_000_000);

    private readonly CurrentDocumentCopier copier = new(client, schemas);

    public async Task<ComparisonResult> CompareAndRepair(string oldIndex, string newIndex, CancellationToken cancellation)
    {
        var repaired = 0L;
        for (var pass = 1; pass <= MostPasses; pass++)
        {
            foreach (var index in (string[])[oldIndex, newIndex]) await client.Refresh(index, cancellation);
            var (documents, differentIds) = await FindLastingDifferences(oldIndex, newIndex, cancellation);
            if (differentIds.Count == 0) return new ComparisonResult(documents, repaired, true);
            foreach (var part in differentIds.Chunk(PageSize.Records)) await copier.Copy(part, oldIndex, newIndex, cancellation);
            repaired += differentIds.Count;
        }
        return new ComparisonResult(0, repaired, false);
    }

    private async Task<(long Documents, IReadOnlyList<string> DifferentIds)> FindLastingDifferences(string oldIndex, string newIndex, CancellationToken cancellation)
    {
        var documents = 0L;
        var suspicious = new List<string>();
        await foreach (var page in ReadPages(oldIndex, cancellation))
        {
            documents += page.Count;
            suspicious.AddRange(await FindDifferences(page.Select(record => record.Id).ToList(), oldIndex, newIndex, cancellation));
        }
        await foreach (var page in ReadPages(newIndex, cancellation))
            suspicious.AddRange(await FindDifferences(page.Select(record => record.Id).ToList(), oldIndex, newIndex, cancellation));
        if (suspicious.Count == 0) return (documents, []);

        await Task.Delay(timeForWritesToArrive, cancellation);
        var lasting = new List<string>();
        foreach (var part in suspicious.Distinct().Chunk(PageSize.Records)) lasting.AddRange(await FindDifferences(part, oldIndex, newIndex, cancellation));
        return (documents, lasting);
    }

    private async Task<IReadOnlyList<string>> FindDifferences(IReadOnlyCollection<string> ids, string oldIndex, string newIndex, CancellationToken cancellation)
    {
        var inOldIndex = await Read(ids, oldIndex, cancellation);
        var inNewIndex = await Read(ids, newIndex, cancellation);
        return ids.Where(id => ValueMeaning.Differs(inOldIndex.GetValueOrDefault(id)?.Fields, inNewIndex.GetValueOrDefault(id)?.Fields)).ToList();
    }

    private Task<IReadOnlyDictionary<string, StoredRecord>> Read(IReadOnlyCollection<string> ids, string index, CancellationToken cancellation) =>
        new DocumentReader(client, new FixedIndices([index]), schemas).ReadByIds(ids, FieldSelection.WholeRecord, cancellation);

    private async IAsyncEnumerable<IReadOnlyList<SourceRecord>> ReadPages(string index, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        var source = new ElasticsearchRecordSource(client, new FixedIndices([index]), index, schemas, idField);
        var range = KeyRange.Everything;
        while (await source.ReadNext(range, PageSize, cancellation) is { Count: > 0 } page)
        {
            yield return page;
            range = range with { AfterId = page[^1].Id };
        }
    }
}
