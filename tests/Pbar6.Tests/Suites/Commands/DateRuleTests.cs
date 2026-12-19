using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Files;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Commands.Running.Starting;
using Pbar6.Scripting.Commands.Running.Watching;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Contracts;
using Pbar6.Tests.World.Helpers;
using Pbar6.Tests.World.Topics;

namespace Pbar6.Tests.Suites.Commands;

public static class DateRuleTests
{
    private const int OrderCount = 60;

    private static readonly TimeWindow Always = new(new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a new run without both dates is refused and changes nothing", NewRunNeedsDates),
        new("an active run is helped without dates, but never started again by that", HelpNeedsNoDates),
        new("production asks for dates too", ProductionNeedsDates),
        new("a file is limited to dates, and a line without a date is not forgotten", FilesKnowDates),
        new("stored messages are limited to dates, and each record belongs to one range", StoredMessagesKnowDates),
    ];

    private static async Task NewRunNeedsDates()
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var window in new[] { TimeWindow.Everything, Always with { Until = null }, Always with { From = null } })
            foreach (var isFull in new[] { false, true })
            {
                var problem = await Expect.Throws<UserDecisionNeededException>(() => Run(world, window, isFull));
                Expect.That(problem.Message.Contains("--from") && problem.Message.Contains("--until"), $"to ask for both dates, but it says: {problem.Message}");
            }
        Expect.That(await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None) is null, "no run");
        await Verify.NothingChanged(world);
        Expect.Equal(ExitCode.Success, await Run(world, Always), "exit code with both dates");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task HelpNeedsNoDates()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await world.CreateEngine(CreateScript(world)).OpenOrJoin(new RunRequest { Window = Always }, CancellationToken.None);
        Expect.Equal(ExitCode.Success, await Run(world, TimeWindow.Everything), "exit code of the helper");
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state of the run that was helped");
        await Expect.Throws<UserDecisionNeededException>(() => Run(world, TimeWindow.Everything));
        Expect.Equal(run.Id, (await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None))!.Id, "newest run after the refusal");
    }

    private static async Task ProductionNeedsDates()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Run(world, TimeWindow.Everything, isProduction: true));
        Expect.That(problem.Message.Contains("--from"), $"to ask for dates first, but it says: {problem.Message}");
        Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Run(world, Always, isProduction: true))).Message.Contains("--first 1000"), "to ask for a small run after that");
    }

    private static async Task FilesKnowDates()
    {
        using var folder = new TemporaryFolder();
        var start = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        JsonObject Describe(int number) => new() { ["orderId"] = number, ["createdAt"] = number % 2 == 0 ? JsonValue.Create(start.AddHours(number).ToUnixTimeMilliseconds()) : JsonValue.Create(start.AddHours(number).ToString("yyyy-MM-ddTHH:mm:ss")) };
        folder.Write("orders.jsonl", Enumerable.Range(1, 100).Select(number => Describe(number).ToJsonString()));
        var source = new FileRecordSource(new FileFolder(folder.Path), "orders.jsonl", "orderId");
        await SourceContract.Check(source.UseDateField("createdAt").During(new TimeWindow(start.AddHours(20), start.AddHours(60))), Enumerable.Range(20, 40).Select(number => number.ToString()).ToList(), "999");
        await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(source.During(Always)));
        folder.Write("orders.jsonl", [Describe(1).ToJsonString(), """{ "orderId": 2 }"""]);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => new FileRecordSource(new FileFolder(folder.Path), "orders.jsonl", "orderId", "createdAt", Always).PlanRanges(KeyRange.Everything, 10, CancellationToken.None));
        Expect.That(problem.Message.Contains("createdAt"), $"the line without a date, but it says: {problem.Message}");
    }

    private static async Task StoredMessagesKnowDates()
    {
        var orders = MadeUpData.CreateOrders(60, 5).ToList();
        await using var world = await TopicWorld.Create(10, orders.Concat(orders.Take(25)));
        await world.CreateCapture().Run(true, CancellationToken.None);
        var ids = orders.Select(order => order.OrderId.ToString()).ToList();
        await SourceContract.Check(world.Stored.During(Always), ids, "987654321");
        var border = await world.FindLastSending();
        var (before, after) = (await ReadIds(world.Stored.During(Always with { Until = border })), await ReadIds(world.Stored.During(Always with { From = border })));
        Expect.Equal(0, before.Intersect(after).Count(), "records in both ranges");
        Expect.That(before.Concat(after).ToHashSet().SetEquals(ids) && after.Count > 0, $"every record in one range, but there are {before.Count} and {after.Count} of {ids.Count}");
    }

    private static async Task<IReadOnlyList<string>> ReadIds(IRecordSource source) =>
        (await source.ReadNext(KeyRange.Everything, new BatchLimit(1_000, long.MaxValue), CancellationToken.None)).Select(record => record.Id).ToList();

    private static ReflowScript CreateScript(TestWorld world) => world.CreateScript(TestWorld.FillCountry()) with
    {
        Source = new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)).UseDateField("CREATED_AT"),
    };

    private static Task<int> Run(TestWorld world, TimeWindow window, bool isFull = false, bool isProduction = false)
    {
        var output = new RecordedOutput();
        var arguments = new CommandArguments(isFull ? ["run", "--full"] : ["run"]);
        var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = isProduction };
        var provider = world.CreateServices(CreateScript(world));
        var finder = Make<RunFinder>(arguments);
        var progress = Make<ProgressLog>();
        var printer = new ReportPrinter(output);
        var worker = Make<RunWorker>(progress, Make<RunWatcher>(progress, printer, WatchingPace.Usual, output), arguments, printer, output);
        var starter = Make<RunStarter>(Make<ProductionGate>(settings, arguments), worker, output);
        var fullWay = Make<FullWay>(Make<TryCommand>(finder, arguments, output), Make<RehearseCommand>(Make<RehearsalPrinter>(output), arguments), starter, settings, output);
        return new RunCommand(starter, fullWay, finder, window, arguments).Execute(CancellationToken.None);

        T Make<T>(params object[] parts) => ActivatorUtilities.CreateInstance<T>(provider, parts);
    }
}
