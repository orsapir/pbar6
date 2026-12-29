using System.Diagnostics;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Requests;

namespace Pbar6.Elasticsearch.Indices;

public sealed class IndexFamilyReader(ElasticsearchClient client, string alias, IndexNaming naming) : IIndexFinder
{
    private static readonly TimeSpan TimeToRemember = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim reading = new(1);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private Answer? newest;
    private long forgottenAt = -1;

    public IndexNaming Naming => naming;

    public string Address => alias;

    public async Task<IReadOnlyList<string>> FindIndices(CancellationToken cancellation) => (await Read(cancellation)).Readable;

    public async Task<IReadOnlyList<string>> FindIndicesNow(CancellationToken cancellation) => (await ReadNow(cancellation)).Readable;

    public async Task<IndexFamily> Read(CancellationToken cancellation)
    {
        await reading.WaitAsync(cancellation);
        try
        {
            return newest is { } known && known.AskedAt > Interlocked.Read(ref forgottenAt) && Stopwatch.GetElapsedTime(known.AskedAt, clock.ElapsedTicks) < TimeToRemember ? known.Family : await ReadNow(cancellation);
        }
        finally
        {
            reading.Release();
        }
    }

    public async Task<IndexFamily> ReadNow(CancellationToken cancellation)
    {
        var askedAt = clock.ElapsedTicks;
        var aliasesByIndex = await client.Get($"{string.Join(',', naming.Wildcards.Prepend(alias))}/_alias", cancellation);
        var family = Describe(aliasesByIndex);
        if (newest is not { } known || known.AskedAt < askedAt) newest = new(family, askedAt);
        return family;
    }

    public void Forget() => Interlocked.Exchange(ref forgottenAt, clock.ElapsedTicks);

    private IndexFamily Describe(JsonObject aliasesByIndex)
    {
        var readable = aliasesByIndex.Where(index => index.Value!["aliases"]?[alias] is not null).Select(index => index.Key).Order(StringComparer.Ordinal).ToList();
        if (!naming.IsKnown) return new IndexFamily(readable, new Dictionary<string, string>(), [], []);
        var others = aliasesByIndex.Select(index => index.Key).Except(readable).Where(naming.Matches).ToList();
        var nextByCurrent = readable
            .Select(current => (Current: current, Next: others.Where(other => naming.IsNewerVersion(other, current)).OrderBy(naming.FindVersion, SchemaVersionOrder.Instance).LastOrDefault()))
            .Where(pair => pair.Next is not null)
            .ToDictionary(pair => pair.Current, pair => pair.Next!);
        var replaced = others.Where(other => readable.Any(current => naming.IsNewerVersion(current, other))).ToList();
        return new IndexFamily(readable, nextByCurrent, replaced, others.Except(replaced).Except(nextByCurrent.Values).ToList());
    }

    private sealed record Answer(IndexFamily Family, long AskedAt);
}
