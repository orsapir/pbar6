using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Running;

public static class SideBySideTests
{
    private const int OrderCount = 240;
    private const int Parts = 4;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("runs of one script work at the same time on different dates", DifferentDatesWorkTogether),
        new("dates that overlap are refused, and the same dates are helped", OverlappingIsRefused),
        new("many starts at the same moment never overlap", SimultaneousStartsNeverOverlap),
        new("a stopped run can't go on while others work on its dates", StoppedRunRespectsOthers),
        new("a command asks which run it should take when several are active", CommandsAskWhichRun),
        new("production is not opened by an active run with other dates", ProductionStaysClosed),
        new("runs of one script share its highest speed", SpeedIsShared),
    ];

    private static async Task DifferentDatesWorkTogether()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var opened = new List<RunInfo>();
        foreach (var window in windows) opened.Add(await Open(world, script, window));
        Expect.Equal(Parts, (await world.Storage.Runs.FindActive(script.Name, CancellationToken.None)).Count, "active runs");
        var ended = await Task.WhenAll(opened.Select(run => Task.Run(() => world.CreateEngine(script).WorkOn(run, CancellationToken.None))));
        Expect.That(ended.All(run => run.State == RunState.Passed), $"all to pass, but they are {string.Join(", ", ended.Select(run => run.State))}");
        Expect.Equal((long)OrderCount, ended.Sum(run => run.RecordCount), "records of all runs together");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task OverlappingIsRefused()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var run = await Open(world, script, windows[1]);
        Expect.Equal(run.Id, (await Open(world, script, windows[1])).Id, "run with the same dates");
        Expect.Equal(run.Id, (await Open(world, script, TimeWindow.Everything)).Id, "run that is helped without dates");
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Open(world, script, windows[1] with { Until = windows[2].Until }));
        Expect.That(problem.Message.Contains(run.Name) && problem.Message.Contains("overlaps"), $"the other run, but it says: {problem.Message}");
        await Expect.Throws<UserDecisionNeededException>(() => world.CreateEngine(script).OpenOrJoin(new RunRequest("everything"), CancellationToken.None));
        await Open(world, script, windows[2]);
        var several = await Expect.Throws<UserDecisionNeededException>(() => Open(world, script, TimeWindow.Everything));
        Expect.That(several.Message.Contains("--name"), $"to choose one, but it says: {several.Message}");
    }

    private static async Task SimultaneousStartsNeverOverlap()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        for (var round = 0; round < 5; round++)
        {
            var wishes = Enumerable.Range(0, 12).Select(number => number % 3 == 0 ? new TimeWindow(windows[number % Parts].From, windows[Math.Min(number % Parts + 1, Parts - 1)].Until) : windows[number % Parts]).ToList();
            await Task.WhenAll(wishes.Select(window => Task.Run(async () =>
            {
                try { await Open(world, script, window, startNew: true); }
                catch (UserDecisionNeededException) { }
            })));
            var active = await world.Storage.Runs.FindActive(script.Name, CancellationToken.None);
            Expect.That(active.Count > 0, "at least one run");
            foreach (var run in active) Expect.That(active.All(other => other.Id == run.Id || !other.Window.Overlaps(run.Window)), $"no overlapping, but these are active: {string.Join(", ", active.Select(one => one.Window))}");
            foreach (var run in active) await world.Storage.Runs.Stop(run.Id, "end of the round", CancellationToken.None);
        }
    }

    private static async Task StoppedRunRespectsOthers()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var stopped = await Open(world, script, windows[0]);
        await world.Storage.Runs.Stop(stopped.Id, "by the test", CancellationToken.None);
        await Open(world, script, windows[1]);
        var wide = await Open(world, script, windows[0], startNew: true);
        await Expect.Throws<UserDecisionNeededException>(() => world.Storage.Control.Continue(stopped.Id, script.Version, CancellationToken.None));
        Expect.Equal(RunState.Stopped, (await world.Storage.Runs.Get(stopped.Id, CancellationToken.None)).State, "state after the refusal");
        await world.Storage.Runs.Stop(wide.Id, "by the test", CancellationToken.None);
        Expect.That(await world.Storage.Control.Continue(stopped.Id, script.Version, CancellationToken.None), "the run to go on beside a run with other dates");
    }

    private static async Task CommandsAskWhichRun()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var first = await Open(world, script, windows[0]);
        Expect.Equal(first.Id, (await Find(world, script)).Id, "the only run");
        var second = await Open(world, script, windows[1]);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Find(world, script));
        Expect.That(problem.Message.Contains(first.Name) && problem.Message.Contains(second.Name), $"both names, but it says: {problem.Message}");
        Expect.Equal(first.Id, (await Find(world, script, "--name", first.Name)).Id, "the run with the name");
    }

    private static async Task ProductionStaysClosed()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = true };
        var gate = new ProductionGate(settings, new AssembledScript(script), world.Storage, new CommandArguments(["run"]));
        await Open(world, script, windows[0]);
        await gate.EnsureMayStart(new RunRequest { Window = windows[0] }, CancellationToken.None);
        await Expect.Throws<UserDecisionNeededException>(() => gate.EnsureMayStart(new RunRequest { Window = windows[1] }, CancellationToken.None));
        await Expect.Throws<UserDecisionNeededException>(() => gate.EnsureMayStart(new RunRequest("a-new-one") { Window = windows[1] }, CancellationToken.None));
    }

    private static async Task SpeedIsShared()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = CreateScript(world);
        var windows = CutIntoParts(world);
        var runs = new[] { await Open(world, script, windows[0]), await Open(world, script, windows[1]), await Open(world, script with { Name = "another-script" }, windows[0]) };
        foreach (var (run, pod) in new[] { (runs[0], "pod 1"), (runs[0], "pod 2"), (runs[1], "pod 3"), (runs[2], "pod 4") })
            await world.Storage.Workers.RenewLeases(run.Id, pod, [], TimeSpan.FromMinutes(1), CancellationToken.None);
        Expect.Equal(3, await world.Storage.Workers.CountSharingSpeed(runs[0].Id, TimeSpan.FromMinutes(1), CancellationToken.None), "processes that share the speed");
        Expect.Equal(2, await world.Storage.Workers.CountSeenWithin(runs[0].Id, TimeSpan.FromMinutes(1), CancellationToken.None), "processes of the first run");
        await world.Storage.Runs.Stop(runs[1].Id, "by the test", CancellationToken.None);
        Expect.Equal(2, await world.Storage.Workers.CountSharingSpeed(runs[0].Id, TimeSpan.FromMinutes(1), CancellationToken.None), "processes after the other run has ended");
    }

    private static Task<RunInfo> Find(TestWorld world, ReflowScript script, params string[] words) =>
        new RunFinder(world.Storage, new AssembledScript(script), new CommandArguments(["status", .. words])).Find(CancellationToken.None);

    private static Task<RunInfo> Open(TestWorld world, ReflowScript script, TimeWindow window, bool startNew = false) =>
        world.CreateEngine(script).OpenOrJoin(new RunRequest(StartNew: startNew) { Window = window }, CancellationToken.None);

    private static ReflowScript CreateScript(TestWorld world) => world.CreateScript(TestWorld.FillCountry()) with
    {
        Source = new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)).UseDateField("CREATED_AT"),
    };

    private static IReadOnlyList<TimeWindow> CutIntoParts(TestWorld world)
    {
        var times = world.OriginalOrders.Values.Select(order => new DateTimeOffset(DateTime.SpecifyKind(order.CreatedAt, DateTimeKind.Utc))).Order().ToList();
        var borders = Enumerable.Range(0, Parts).Select(part => times[part * OrderCount / Parts]).Append(times[^1].AddSeconds(1)).ToList();
        return borders.Zip(borders.Skip(1), (from, until) => new TimeWindow(from, until)).ToList();
    }
}
