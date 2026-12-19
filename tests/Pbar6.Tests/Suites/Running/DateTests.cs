using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Documents.Dates;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Sql.Storage.RunTables;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Contracts;

namespace Pbar6.Tests.Suites.Running;

public static class DateTests
{
    private const int OrderCount = 200;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a run on dates changes only the records of these dates, from the first moment until just before the last", OnlyTheseDatesChange),
        new("a worker that helps a run uses the dates of the run", HelpersUseSameDates),
        new("a table and an index with dates keep the contract of a source", DatedSourcesKeepContract),
        new("a source without a date field refuses dates and says what to do", MissingDateFieldIsExplained),
        new("dates can be typed as a day, a time or milliseconds", DatesAreUnderstood),
        new("task tables from before the dates still work", OldTaskTablesWork),
        new("production accepts a script after one run of this version passed", PassedVersionIsKnown),
    ];

    private static async Task OnlyTheseDatesChange()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (window, inside) = ChooseWindow(world);
        var run = await Work(world, CreateScript(world), window);
        Expect.Equal(RunState.Passed, run.State, "state");
        Expect.Equal(window, run.Window, "dates of the run");
        Expect.Equal((long)inside.Count, run.RecordCount, "records of the run");
        var report = await world.ReportOn(run);
        Expect.Equal((long)inside.Count, report.CountsOf(RunPhase.SecondPass).Read, "records in the second pass");
        foreach (var (id, document) in await world.ReadDocuments())
            Expect.Equal(inside.Contains(id), document["country"] is not null, $"document {id} of {world.OriginalOrders[id].CreatedAt:O} to be changed");
    }

    private static async Task HelpersUseSameDates()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (window, inside) = ChooseWindow(world);
        var script = CreateScript(world);
        var run = await world.CreateEngine(script).OpenOrJoin(new RunRequest { Window = window }, CancellationToken.None);
        await Expect.Throws<UserDecisionNeededException>(() => world.CreateEngine(script).OpenOrJoin(new RunRequest { Window = window with { Until = null } }, CancellationToken.None));
        var helper = world.CreateEngine(script);
        var ended = await helper.WorkOn(await helper.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
        Expect.Equal(run.Id, ended.Id, "run that was helped");
        Expect.Equal((long)inside.Count, (await world.ReportOn(ended)).CountsOf(RunPhase.Work).Read, "records that the helper read");
        await world.Storage.Control.StartUndo(run.Id, script.Version, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await helper.WorkOn(await world.Storage.Runs.Get(run.Id, CancellationToken.None), CancellationToken.None)).State, "state after undo");
    }

    private static async Task DatedSourcesKeepContract()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (window, inside) = ChooseWindow(world);
        var index = world.ConnectIndex();
        await world.Index.Refresh();
        var search = new ElasticsearchRecordSource(world.Search, index.Family, index.ReadAlias, index.Schemas, new SortField("orderId", true), dates: new SearchDates("createdAt", TimeWindow.Everything));
        var ids = inside.Select(long.Parse).Order().Select(id => id.ToString()).ToList();
        foreach (var source in (IDatedSource[])[CreateTable(world), search])
        {
            await SourceContract.Check(source.During(window), ids, "999999");
            Expect.Equal((long)world.OriginalOrders.Count(order => order.Value.CreatedAt >= window.From!.Value.UtcDateTime), (await source.During(window with { Until = null }).PlanRanges(KeyRange.Everything, 50, CancellationToken.None)).RecordCount, $"records of {source.GetType().Name} without an end");
            Expect.Equal((long)OrderCount, (await source.During(window).During(TimeWindow.Everything).PlanRanges(KeyRange.Everything, 50, CancellationToken.None)).RecordCount, $"records of {source.GetType().Name} without dates");
        }
    }

    private static async Task MissingDateFieldIsExplained()
    {
        await using var world = await TestWorld.Create(20);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Work(world, world.CreateScript(TestWorld.FillCountry()), new TimeWindow(DateTimeOffset.UtcNow, null)));
        Expect.That(problem.Message.Contains(".DateField("), $"how to name the date, but it says: {problem.Message}");
        await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)).UseDateField("KIND")));
    }

    private static async Task DatesAreUnderstood()
    {
        var expected = new DateTimeOffset(2026, 12, 1, 12, 30, 0, TimeSpan.Zero);
        foreach (var text in new[] { "2026-12-01T12:30", "2026-12-01T14:30+02:00", expected.ToUnixTimeMilliseconds().ToString() })
            Expect.Equal(expected, Read("--from", text).From!.Value, $"time of {text}");
        Expect.Equal(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), Read("--until", "2026-12-02").Until!.Value, "a day");
        foreach (var words in new string[][] { ["--from", "yesterday"], ["--from", "1796126400"], ["--from", "12"], ["--from", "2026-12-02", "--until", "2026-12-01"] })
            await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(Read(words)));
    }

    private static async Task OldTaskTablesWork()
    {
        await using var world = await TestWorld.Create(20);
        var run = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        await world.ExecuteSql($"drop table {RunRows.DatesTable}");
        var seen = (await new SqlRunMonitor(world.OrderDatabase).ListNewest(5, CancellationToken.None)).Single();
        Expect.Equal(TimeWindow.Everything, seen.Run.Window, "dates of an old run");
        await world.Storage.Schema.EnsureCreated(CancellationToken.None);
        Expect.Equal(run, await world.Storage.Runs.Get(run.Id, CancellationToken.None), "old run in the new tables");
    }

    private static async Task PassedVersionIsKnown()
    {
        await using var world = await TestWorld.Create(20);
        var script = world.CreateScript(TestWorld.FillCountry());
        await world.Storage.Schema.EnsureCreated(CancellationToken.None);
        Expect.That(!await world.Storage.Runs.HasPassed(script.Name, script.Version, CancellationToken.None), "no passed run at the start");
        await world.RunToEnd(script);
        Expect.That(await world.Storage.Runs.HasPassed(script.Name, script.Version, CancellationToken.None), "the passed run to be known");
        Expect.That(!await world.Storage.Runs.HasPassed(script.Name, "another version", CancellationToken.None), "another version not to be known");
    }

    private static TimeWindow Read(params string[] words) => TimeWindowChoice.Read(new CommandArguments(["run", .. words]));

    private static async Task<RunInfo> Work(TestWorld world, ReflowScript script, TimeWindow window)
    {
        var engine = world.CreateEngine(script);
        return await engine.WorkOn(await engine.OpenOrJoin(new RunRequest { Window = window }, CancellationToken.None), CancellationToken.None);
    }

    private static ReflowScript CreateScript(TestWorld world) => world.CreateScript(TestWorld.FillCountry()) with { Source = CreateTable(world) };

    private static IDatedSource CreateTable(TestWorld world) => new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)).UseDateField("CREATED_AT");

    private static (TimeWindow Window, HashSet<string> Inside) ChooseWindow(TestWorld world)
    {
        var times = world.OriginalOrders.Values.Select(order => order.CreatedAt).Order().ToList();
        var (from, until) = (DateTime.SpecifyKind(times[OrderCount / 4], DateTimeKind.Utc), DateTime.SpecifyKind(times[OrderCount / 2], DateTimeKind.Utc));
        return (new TimeWindow(from, until), world.OriginalOrders.Where(order => order.Value.CreatedAt >= from && order.Value.CreatedAt < until).Select(order => order.Key).ToHashSet());
    }
}
