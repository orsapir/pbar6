using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed class IndexComparison(ElasticsearchClient client, IndexSchemas schemas, SortField idField, TimeSpan timeForWritesToArrive)
{
    private static readonly BatchLimit PageSize = new(1_000, 16_000_000);

    public async Task<ComparisonResult> Compare(string oldIndex, string newIndex, CancellationToken cancellation)
    {
        foreach (var index in (string[])[oldIndex, newIndex]) await EnsureReadable(index, cancellation);
        var documents = 0L;
        var suspicious = new HashSet<string>();
        await foreach (var page in ReadPages(oldIndex, cancellation))
        {
            documents += page.Count;
            await FindSuspicious(page);
        }
        await foreach (var page in ReadPages(newIndex, cancellation)) await FindSuspicious(page);
        if (suspicious.Count == 0) return new ComparisonResult(documents, []);

        await Task.Delay(timeForWritesToArrive, cancellation);
        var lasting = new List<IndexDifference>();
        foreach (var part in suspicious.Chunk(PageSize.Records)) lasting.AddRange(await FindDifferences(part, oldIndex, newIndex, cancellation));
        return new ComparisonResult(documents, lasting);

        async Task FindSuspicious(IReadOnlyList<SourceRecord> page) =>
            suspicious.UnionWith((await FindDifferences(page.Select(record => record.Id).ToList(), oldIndex, newIndex, cancellation)).Select(difference => difference.Id));
    }

    private async Task EnsureReadable(string index, CancellationToken cancellation)
    {
        try
        {
            await client.Refresh(index, cancellation);
        }
        catch (InvalidOperationException problem)
        {
            throw new UserDecisionNeededException($"The index {index} can't be read. Perhaps its name is wrong, or the reindex job deleted it already. {problem.Message}");
        }
    }

    private async Task<IReadOnlyList<IndexDifference>> FindDifferences(IReadOnlyCollection<string> ids, string oldIndex, string newIndex, CancellationToken cancellation)
    {
        var inOldIndex = await Read(ids, oldIndex, cancellation);
        var inNewIndex = await Read(ids, newIndex, cancellation);
        return ids.Where(id => ValueMeaning.Differs(inOldIndex.GetValueOrDefault(id)?.Fields, inNewIndex.GetValueOrDefault(id)?.Fields))
            .Select(id => new IndexDifference(id, !inNewIndex.ContainsKey(id) ? DifferenceKind.MissingInNew : inOldIndex.ContainsKey(id) ? DifferenceKind.OtherValues : DifferenceKind.OnlyInNew))
            .ToList();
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
