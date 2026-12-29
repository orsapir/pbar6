using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Documents;

namespace Pbar6.MadeUp;

public sealed class MinuteSource(TimeProvider clock, TimeWindow window, bool isProduction) : IDatedSource
{
    private const long MillisecondsPerMinute = 60_000;

    private static readonly TimeWindow FirstDay = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));

    public IDatedSource UseDateField(string field) => this;

    public IDatedSource During(TimeWindow wanted) => new MinuteSource(clock, wanted, isProduction);

    public Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation)
    {
        var minutes = FindInRange(scope).ToList();
        string?[] edges = [scope.AfterId, .. minutes.Chunk(recordsPerRange).SkipLast(1).Select(chunk => $"{chunk[^1]}"), scope.UpToId];
        return Task.FromResult(new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), minutes.Count));
    }

    public Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<SourceRecord>>(FindInRange(range).Take(limit.Records).Select(Describe).ToList());

    public Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation)
    {
        var (first, last) = FindBorders();
        return Task.FromResult<IReadOnlyList<SourceRecord>>(ids.Select(long.Parse).Where(minute => minute >= first && minute <= last).Order().Select(Describe).ToList());
    }

    public Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) => Task.FromResult(NextRecord.At(FindInRange(range).Select(minute => $"{minute}").FirstOrDefault()));

    private IEnumerable<long> FindInRange(KeyRange range)
    {
        var (first, last) = FindBorders();
        if (range.AfterId is not null) first = Math.Max(first, long.Parse(range.AfterId) + 1);
        if (range.UpToId is not null) last = Math.Min(last, long.Parse(range.UpToId));
        for (var minute = first; minute <= last; minute++) yield return minute;
    }

    private (long First, long Last) FindBorders()
    {
        if (isProduction) throw new UserDecisionNeededException("This script tests pbar with made-up records, and it never works in production. Choose another place, such as --on load.");
        var chosen = window.IsEverything ? FirstDay : window;
        var (from, until) = (chosen.From ?? FirstDay.From!.Value, chosen.Until ?? clock.GetUtcNow());
        if (until > clock.GetUtcNow()) until = clock.GetUtcNow();
        return ((long)Math.Ceiling(from.ToUnixTimeMilliseconds() / (double)MillisecondsPerMinute), (until.ToUnixTimeMilliseconds() - 1) / MillisecondsPerMinute);
    }

    private static SourceRecord Describe(long minute)
    {
        var fields = JsonSerializer.SerializeToNode(new Minute { MinuteId = minute, StartsAt = DateTimeOffset.FromUnixTimeMilliseconds(minute * MillisecondsPerMinute).UtcDateTime }, ElasticsearchValueFormat.Default.SerializerOptions)!.AsObject();
        return new SourceRecord($"{minute}", fields, fields);
    }
}
