using System.Collections.Concurrent;
using Pbar6.Core.Records.Reading;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;
using Pbar6.Sql.Tables.Partitions;

namespace Pbar6.Sql.Tables.Slices;

public sealed class SliceReader(SqlDatabase database, TableMapping mapping, PartitionGuide partitions, PartitionTime time, (IEnumerable<string> Conditions, IEnumerable<SqlArgument> Arguments) always, Func<IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyList<(SourceRecord Record, long Bytes)>>> readByIds)
{
    private const int MostKeysInMemory = 250_000;
    private const int RecordsPerSliceWhenUnplanned = 45_000;
    private const int MostOpenSlices = 64;
    private const int FirstRecordsPerRequest = 100;
    private const int MostRecordsPerRequest = 900;

    private readonly TimePositionOrder order = new(mapping.IdColumn.Type == typeof(long));
    private readonly ConcurrentDictionary<string, SliceKeys> openSlices = new();
    private readonly Lock synchronization = new();
    private readonly SortedSet<TimePosition> borders = new(new TimePositionOrder(mapping.IdColumn.Type == typeof(long)));
    private double bytesPerRecord;

    public async Task<SourcePlan> Plan(KeyRange scope, int recordsPerRange, CancellationToken cancellation)
    {
        var (after, upTo) = (TimePosition.Parse(scope.AfterId), TimePosition.Parse(scope.UpToId));
        var (found, records) = await CreatePlanner().Plan(after, upTo, recordsPerRange, cancellation);
        if (upTo is { Id.Length: > 0 } && records <= MostKeysInMemory) (found, records) = CutExactly(await LoadKeys(after, upTo, cancellation) ?? throw new InvalidOperationException("A small range had too many records."), upTo, recordsPerRange);
        Remember(found);
        string?[] edges = [scope.AfterId, .. found.Select(border => border.ToString()), scope.UpToId];
        return new SourcePlan(edges.Zip(edges.Skip(1), (start, end) => new KeyRange(start, end)).ToList(), records);
    }

    public async Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit batch, CancellationToken cancellation)
    {
        var (after, upTo) = (TimePosition.Parse(range.AfterId), TimePosition.Parse(range.UpToId));
        while (await FindNextPage(after, upTo, batch.Records, cancellation) is { Count: > 0 } page)
        {
            var records = await ReadPage(page, batch.Bytes, cancellation);
            if (records.Count > 0) return records;
            after = page[^1];
        }
        return [];
    }

    public async Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) =>
        (await FindNextPage(TimePosition.Parse(range.AfterId), TimePosition.Parse(range.UpToId), 1, cancellation)).Select(position => new NextRecord(position.Id, position.ToString())).FirstOrDefault();

    private async Task<IReadOnlyList<TimePosition>> FindNextPage(TimePosition? after, TimePosition? upTo, int count, CancellationToken cancellation)
    {
        while (true)
        {
            var end = FindNextBorder(after, upTo) ?? upTo;
            var slice = await Open(after, end, cancellation);
            if (slice is null) continue;
            if (slice.Take(after, upTo, count) is { Count: > 0 } page) return page;
            openSlices.TryRemove(NameOf(end), out _);
            if (end == upTo) return [];
            after = end;
        }
    }

    private async Task<SliceKeys?> Open(TimePosition? after, TimePosition? end, CancellationToken cancellation)
    {
        if (openSlices.TryGetValue(NameOf(end), out var open) && open.StartsBefore(after)) return open;
        if (after is null && end is null && await TryAddBorders(after, end, cancellation)) return null;
        if (await LoadKeys(after, end, cancellation) is not { } loaded)
            return await TryAddBorders(after, end, cancellation) ? null : await LoadKeys(after, end, cancellation, int.MaxValue);
        if (openSlices.Count >= MostOpenSlices) openSlices.Clear();
        return openSlices[NameOf(end)] = loaded;
    }

    private async Task<bool> TryAddBorders(TimePosition? after, TimePosition? end, CancellationToken cancellation)
    {
        var (found, _) = await CreatePlanner().Plan(after, end, RecordsPerSliceWhenUnplanned, cancellation);
        Remember(found);
        return found.Count > 0;
    }

    private async Task<SliceKeys?> LoadKeys(TimePosition? after, TimePosition? end, CancellationToken cancellation, int most = MostKeysInMemory)
    {
        var condition = Limit(after, end);
        var positions = new List<TimePosition>();
        await database.Query(async session =>
        {
            await session.ReadWhile($"select {mapping.IdColumn.Name}, {time.Column} from {mapping.Table}{condition.Where}", row =>
            {
                positions.Add(new TimePosition(time.ReadMinute(row.Value(1)) ?? TimePosition.WithoutTime, row.Text(0)));
                return positions.Count <= most;
            }, condition.Arguments);
            return positions.Count;
        }, cancellation);
        if (positions.Count > most) return null;
        foreach (var position in positions.Where(position => position.Minute != TimePosition.WithoutTime)) partitions.Times.Remember(position.Id, position.Minute);
        return new SliceKeys(after, [.. positions.Order(order)], order);
    }

    private async Task<IReadOnlyList<SourceRecord>> ReadPage(IReadOnlyList<TimePosition> page, long mostBytes, CancellationToken cancellation)
    {
        var records = new List<SourceRecord>();
        var bytes = 0L;
        for (var done = 0; done < page.Count && bytes < mostBytes;)
        {
            var part = page.Skip(done).Take(ChooseRequestSize(mostBytes)).ToList();
            var found = (await readByIds(part.Select(position => position.Id).ToList(), cancellation)).ToDictionary(entry => entry.Record.Id);
            foreach (var position in part.Where(position => found.ContainsKey(position.Id)))
            {
                records.Add(found[position.Id].Record with { Position = position.ToString() });
                bytes += found[position.Id].Bytes;
                if (bytes >= mostBytes) break;
            }
            if (found.Count > 0) bytesPerRecord = found.Values.Average(entry => entry.Bytes);
            done += part.Count;
        }
        return records;
    }

    private int ChooseRequestSize(long mostBytes) => bytesPerRecord == 0 ? FirstRecordsPerRequest : (int)Math.Clamp(mostBytes / 2 / bytesPerRecord, 1, MostRecordsPerRequest);

    private static (IReadOnlyList<TimePosition> Borders, long Records) CutExactly(SliceKeys keys, TimePosition upTo, int recordsPerRange)
    {
        var positions = keys.Take(null, upTo, int.MaxValue);
        return (positions.Chunk(recordsPerRange).SkipLast(1).Select(part => part[^1]).ToList(), positions.Count);
    }

    private TimeSlicePlanner CreatePlanner() => new(database, mapping, time, Limit, order);

    private SliceCondition Limit(TimePosition? after, TimePosition? upTo) => new(mapping, time, always, after, upTo);

    private void Remember(IEnumerable<TimePosition> found)
    {
        lock (synchronization) borders.UnionWith(found);
    }

    private TimePosition? FindNextBorder(TimePosition? after, TimePosition? upTo)
    {
        lock (synchronization) return (after is null ? borders : borders.GetViewBetween(after, new TimePosition(long.MaxValue, ""))).FirstOrDefault(border => order.IsInside(border, after, upTo) && border != upTo);
    }

    private static string NameOf(TimePosition? end) => end?.ToString() ?? "";
}
