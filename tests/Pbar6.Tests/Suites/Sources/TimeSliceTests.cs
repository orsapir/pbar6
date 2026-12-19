using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Sql.Tables;
using Pbar6.Sql.Tables.Mapping;
using Pbar6.Sql.Tables.Partitions;
using Pbar6.Sql.Tables.Slices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Contracts;

namespace Pbar6.Tests.Suites.Sources;

public static class TimeSliceTests
{
    private const string Table = "EVENTS";
    private const int EventCount = 400;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a table that is cut by time keeps the contract of a source, also with a crowded minute and without a date", SlicedSourceKeepsContract),
        new("a table that is cut by milliseconds keeps the contract of a source", MillisecondsKeepContract),
        new("a whole run, its second pass and a first small run work on time slices", RunWorksOnSlices),
        new("a record whose date changed is still found", MovedRecordIsFound),
        new("positions come in the order of the database", PositionsAreOrdered),
    ];

    private static Task SlicedSourceKeepsContract() => CheckEvents(typeof(DateTime));

    private static Task MillisecondsKeepContract() => CheckEvents(typeof(long));

    private static async Task CheckEvents(Type dateType)
    {
        await using var world = await TestWorld.Create(20);
        var dialect = world.OrderDatabase.Dialect;
        await world.ExecuteSql($"create table {Table} (EVENT_ID {dialect.ShortTextType} not null primary key, HAPPENED_AT {dialect.ColumnType(dateType)}, TEXT {dialect.ShortTextType})");
        var random = new Random(5);
        var start = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var ids = Enumerable.Range(0, EventCount).Select(_ => CreateGuid(random)).ToList();
        await world.OrderDatabase.Change(session => session.ExecuteForEach($"insert into {Table} (EVENT_ID, HAPPENED_AT, TEXT) values (:id, :happened_at, 'x')", ids.Select((id, index) => (id, index)).ToList(), entry =>
        [
            ("id", entry.id),
            ("happened_at", ToParameter(entry.index switch { < 100 => start.AddMinutes(7).AddSeconds(entry.index % 60), < 130 => null, _ => start.AddSeconds(random.Next(40 * 86_400)) })),
        ]), CancellationToken.None);
        ColumnMapping date = new("HAPPENED_AT", dateType);
        var mapping = new TableMapping(Table, new("EVENT_ID", typeof(string)), [new("EVENT_ID", typeof(string)), date, new("TEXT", typeof(string))]);
        var source = new SqlRecordSource(world.OrderDatabase, mapping, new PartitionGuide(world.OrderDatabase, mapping, "happened_at")).UseDateField("HAPPENED_AT");
        Expect.That((await source.PlanRanges(KeyRange.Everything, 7, CancellationToken.None)).Ranges.All(range => range.AfterId?.StartsWith("time:", StringComparison.Ordinal) != false), "ranges of time");
        await SourceContract.Check(source, ids, "999999");
        var window = new TimeWindow(start.AddMinutes(7).AddSeconds(30), start.AddDays(20));
        Expect.Equal((await source.During(window).PlanRanges(KeyRange.Everything, 50, CancellationToken.None)).RecordCount, (long)await CountRead(source.During(window)), "records inside of the dates");

        object? ToParameter(DateTime? time) => time is null ? null : dateType == typeof(long) ? new DateTimeOffset(time.Value).ToUnixTimeMilliseconds() : dialect.ToParameter(JsonValue.Create(time.Value.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")), typeof(DateTime));
    }

    private static async Task RunWorksOnSlices()
    {
        await using var world = await TestWorld.Create(200);
        world.CutsByTime = true;
        var script = world.CreateScript(TestWorld.FillCountry());
        var engine = world.CreateEngine(script);
        var small = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(FirstRecords: 33), CancellationToken.None), CancellationToken.None);
        var report = await world.ReportOn(small);
        Expect.Equal((RunState.Passed, 33L, 33L), (small.State, small.RecordCount, report.CountsOf(RunPhase.Work).Read), "a small first run");
        Expect.Equal(33, (await world.ReadOrders()).Values.Count(order => order.Country is not null), "changed orders of the small run");
        var whole = await world.RunToEnd(script);
        var counts = (await world.ReportOn(whole)).CountsOf(RunPhase.SecondPass);
        Expect.Equal((RunState.Passed, 200L), (whole.State, counts.Read), "the whole run");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task MovedRecordIsFound()
    {
        await using var world = await TestWorld.Create(40);
        world.CutsByTime = true;
        var source = (SqlRecordSource)world.CreateScript(TestWorld.FillCountry()).Source;
        await source.ReadNext(KeyRange.Everything, new BatchLimit(40, long.MaxValue), CancellationToken.None);
        await world.Tables.Save(world.OriginalOrders["70"] with { CreatedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc) }, CancellationToken.None);
        Expect.Equal(1, (await source.ReadByIds(["70"], CancellationToken.None)).Count, "the record with its new date");
    }

    private static Task PositionsAreOrdered()
    {
        TimePosition[] ordered = [new(5, ""), new(5, "9"), new(5, "10"), new(6, ""), new(TimePosition.WithoutTime, "1")];
        Expect.That(ordered.Reverse().Order(new TimePositionOrder(true)).SequenceEqual(ordered), "numbers in the order of numbers");
        Expect.That(string.CompareOrdinal("10", "9") < 0 && new TimePositionOrder(false).Compare(new(5, "10"), new(5, "9")) < 0, "texts in the order of texts");
        Expect.Equal(ordered[2], TimePosition.Parse(ordered[2].ToString()), "a position that was written and read");
        return Task.CompletedTask;
    }

    private static async Task<int> CountRead(Pbar6.Core.Databases.Sources.IRecordSource source)
    {
        var (count, range) = (0, KeyRange.Everything);
        while (await source.ReadNext(range, new BatchLimit(50, long.MaxValue), CancellationToken.None) is { Count: > 0 } page) (count, range) = (count + page.Count, range with { AfterId = page[^1].Position });
        return count;
    }

    private static string CreateGuid(Random random)
    {
        var bytes = new byte[16];
        random.NextBytes(bytes);
        return new Guid(bytes).ToString();
    }
}
