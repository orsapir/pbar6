using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Files;
using Pbar6.Laptop.Simulation;
using Pbar6.Laptop.Simulation.Probing;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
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
        new("a run for all of time needs the word everything, and takes every record", EverythingIsSaid),
        new("a run larger than the limit says how large it is, and starts only after a yes", LargeRunNeedsYes),
        new("a look through a source larger than the limit asks for dates first", LargeSourceIsNotLookedThrough),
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

    private static async Task EverythingIsSaid()
    {
        foreach (var isFull in new[] { false, true })
        {
            await using var world = await TestWorld.Create(OrderCount);
            await world.Tables.Save(world.OriginalOrders["20"] with { CreatedAt = new DateTime(1950, 1, 1) }, CancellationToken.None);
            await world.Tables.Save(world.OriginalOrders["580"] with { CreatedAt = new DateTime(2150, 1, 1) }, CancellationToken.None);
            Expect.Equal(ExitCode.Success, await Run(world, Always), "exit code with both dates");
            Expect.Equal("20 580", string.Join(' ', (await world.ReadOrders()).Values.Where(order => order.Country is null).Select(order => order.OrderId).Order()), "records with a wrong date, which are not between these dates");
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Run(world, Always, isFull, options: "--everything"));
            Expect.That(problem.Message.Contains("Choose one"), $"dates and everything together to be refused, but it says: {problem.Message}");
            Expect.Equal(ExitCode.Success, await Run(world, TimeWindow.Everything, isFull, options: "--everything"), "exit code for all of time");
            Expect.That((await world.ReadOrders()).Values.All(order => order.Country == MadeUpData.CountryOf(order.CustomerId)), "every record to have its country");
            await world.ExecuteSql("update ORDERS set CREATED_AT = null where ORDER_ID = 30");
            var script = CreateScript(world);
            Expect.Equal("False True", $"{(await ReadIds(script.During(Always).Source)).Contains("30")} {(await ReadIds(script.Source)).Contains("30")}", "a record without a date between dates, and in everything");
        }
    }

    private static async Task LargeRunNeedsYes()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var engine = world.CreateEngine(CreateScript(world), TestWorld.QuickSettings with { AskAboveRecords = OrderCount - 1, MaxRecordsPerSecond = null });
        var problem = await Expect.Throws<UserDecisionNeededException>(() => engine.OpenOrJoin(new RunRequest { Window = Always }, CancellationToken.None));
        Expect.That(problem.Message.Contains($"reads {OrderCount} records in about 3 tasks") && problem.Message.Contains("36,525.0 days") && problem.Message.Contains("--accept-size"), $"the size and how to go on, but it says: {problem.Message}");
        Expect.That(await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None) is null, "no run and no tasks");
        await Verify.NothingChanged(world);
        var small = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(FirstRecords: 10) { Window = Always }, CancellationToken.None), CancellationToken.None);
        Expect.Equal(10L, small.RecordCount, "records of a small run, which needs no yes");
        var whole = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(StartNew: true) { Window = Always, SizeIsAccepted = true }, CancellationToken.None), CancellationToken.None);
        Expect.Equal((RunState.Passed, (long)OrderCount), (whole.State, whole.RecordCount), "the whole run after a yes");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task LargeSourceIsNotLookedThrough()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var small = TestWorld.QuickSettings with { AskAboveRecords = OrderCount - 1 };
        var assembled = new AssembledScript(CreateScript(world));
        var date = new DateTimeOffset(world.OriginalOrders["400"].CreatedAt);
        var oneRecord = new TimeWindow(date, date.AddMilliseconds(1));
        foreach (var look in new Func<TimeWindow, string[], Task<int>>[] { Rehearse, Simulate })
        {
            var problem = await Expect.Throws<UserDecisionNeededException>(() => look(TimeWindow.Everything, []));
            Expect.That(problem.Message.Contains($"has {OrderCount} records, of all time") && problem.Message.Contains("choose dates with --from and --until") && problem.Message.Contains("Nothing was read"), $"the size and dates to choose, but it says: {problem.Message}");
            Expect.Equal(ExitCode.Success, await look(oneRecord, []), "exit code for one record");
            Expect.Equal(ExitCode.Success, await look(TimeWindow.Everything, ["--accept-size"]), "exit code after a yes");
        }

        Task<int> Rehearse(TimeWindow window, string[] options) => Create<RehearseCommand>(window, options, new RehearsalPrinter(new RecordedOutput()), new DeployAdvice(null!, small, new CommandStarter(false, true, "load", [], null), assembled, new CommandArguments([]), new RecordedOutput()));

        Task<int> Simulate(TimeWindow window, string[] options) =>
            Create<SimulateCommand>(window, options, new SampleTaker(assembled.During(window), small, window), new ValueProber(), Array.Empty<IScenario>(), new RecordedOutput(), new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>() });

        Task<int> Create<TCommand>(TimeWindow window, string[] options, params object[] parts) where TCommand : ICommand =>
            ActivatorUtilities.CreateInstance<TCommand>(world.CreateServices(CreateScript(world).During(window), small), [.. parts, .. typeof(TCommand) == typeof(RehearseCommand) ? [window] : Array.Empty<object>(), new CommandArguments(["look", .. options])]).Execute(CancellationToken.None);
    }

    private static async Task HelpNeedsNoDates()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await world.CreateEngine(CreateScript(world)).OpenOrJoin(new RunRequest { Window = Always }, CancellationToken.None);
        Expect.Equal(ExitCode.Success, await Run(world, TimeWindow.Everything), "exit code of the helper");
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state of the run that was helped");
        await Expect.Throws<UserDecisionNeededException>(() => Run(world, TimeWindow.Everything));
        Expect.Equal(run.Id, (await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None))!.Id, "newest run after the refusal");
        await world.CreateEngine(CreateScript(world)).OpenOrJoin(new RunRequest(StartNew: true) { Window = Always with { Until = Always.From!.Value.AddYears(50) } }, CancellationToken.None);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Run(world, TimeWindow.Everything, options: "--everything"));
        Expect.That(problem.Message.Contains("still working"), $"somebody who wants everything not to help a run of some dates, but it says: {problem.Message}");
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

    private static Task<int> Run(TestWorld world, TimeWindow window, bool isFull = false, bool isProduction = false, params string[] options)
    {
        var output = new RecordedOutput();
        var arguments = new CommandArguments([.. isFull ? ["run", "--full"] : new[] { "run" }, .. options]);
        var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = isProduction };
        var provider = world.CreateServices(CreateScript(world));
        var finder = Make<RunFinder>(arguments);
        var progress = Make<ProgressLog>();
        var printer = new ReportPrinter(output);
        var worker = Make<RunWorker>(progress, Make<RunWatcher>(progress, printer, WatchingPace.Usual, output), arguments, printer, output);
        var advice = Make<DeployAdvice>(settings, new CommandStarter(false, false, "load", [], null), arguments, output);
        var starter = Make<RunStarter>(Make<ProductionGate>(settings, arguments), worker, advice, output);
        var fullWay = Make<FullWay>(Make<TryCommand>(finder, arguments, output), Make<RehearseCommand>(Make<RehearsalPrinter>(output), advice, window, arguments), starter, settings, output);
        return new RunCommand(starter, fullWay, finder, window, arguments).Execute(CancellationToken.None);

        T Make<T>(params object[] parts) => ActivatorUtilities.CreateInstance<T>(provider, parts);
    }
}
