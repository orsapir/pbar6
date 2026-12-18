using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Reindexing;
using Pbar6.Elasticsearch.Requests;

namespace Pbar6.Elasticsearch.Indices;

public sealed class IndexFamilyReader(ElasticsearchClient client, string alias, IndexNamePattern? pattern = null, string? indexForNewRecords = null) : IIndexFinder
{
    private static readonly TimeSpan TimeToRemember = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim reading = new(1);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private IndexFamily? remembered;
    private TimeSpan rememberedUntil;

    public async Task<IReadOnlyList<string>> FindIndices(CancellationToken cancellation) => (await Read(cancellation)).Readable;

    public async Task<IndexFamily> Read(CancellationToken cancellation)
    {
        await reading.WaitAsync(cancellation);
        try
        {
            return remembered is not null && clock.Elapsed < rememberedUntil ? remembered : await ReadNow(cancellation);
        }
        finally
        {
            reading.Release();
        }
    }

    public async Task<IndexFamily> ReadNow(CancellationToken cancellation)
    {
        var startedAt = clock.Elapsed;
        var aliasesByIndex = await client.Get($"{alias}{(pattern is null ? "" : "," + pattern.Wildcard)}/_alias", cancellation);
        var family = Describe(aliasesByIndex);
        (remembered, rememberedUntil) = (family, startedAt + TimeToRemember);
        return family;
    }

    public async Task<PlaceForNewRecords> FindPlaceForNewRecords(IndexFamily family, CancellationToken cancellation)
    {
        var canRequireAlias = (await client.ReadFeatures(cancellation)).CanRequireAlias;
        if (indexForNewRecords is null)
            return family.Readable.Count == 1
                ? new PlaceForNewRecords(alias, family.Readable[0], canRequireAlias)
                : throw new UserDecisionNeededException($"{alias} stands for {family.Readable.Count} indices. Set 'indexForNewRecords' to say where new records belong.");
        var realIndex = (await client.Get($"{indexForNewRecords}/_alias", cancellation)).Select(index => index.Key).Max(StringComparer.Ordinal)!;
        return new PlaceForNewRecords(indexForNewRecords, realIndex, canRequireAlias && realIndex != indexForNewRecords);
    }

    private IndexFamily Describe(JsonObject aliasesByIndex)
    {
        var readable = aliasesByIndex.Where(index => index.Value!["aliases"]?[alias] is not null).Select(index => index.Key).Order(StringComparer.Ordinal).ToList();
        if (pattern is null) return new IndexFamily(readable, new Dictionary<string, string>(), []);
        var others = aliasesByIndex.Select(index => index.Key).Except(readable).Where(pattern.Matches).ToList();
        var nextByCurrent = readable
            .Select(current => (Current: current, Next: others.Where(other => pattern.IsNewerVersion(other, current)).Order(pattern.VersionOrder).LastOrDefault()))
            .Where(pair => pair.Next is not null)
            .ToDictionary(pair => pair.Current, pair => pair.Next!);
        return new IndexFamily(readable, nextByCurrent, others.Where(other => readable.Any(current => pattern.IsNewerVersion(current, other))).ToList());
    }
}
