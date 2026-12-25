using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Scripting;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Running;

public static class ProcessingTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a run changes only the wanted field in both databases", ChangesOnlyWantedField),
        new("a second run finds nothing to change", SecondRunChangesNothing),
        new("filtered records stay as they are", FilteredRecordsStay),
        new("two filters in one script both count", TwoFiltersBothCount),
        new("a filter can use what was joined, and what it leaves out is not joined further", JoinedFilterStopsEarly),
        new("every record has exactly one outcome", EveryRecordHasOneOutcome),
        new("processes that start at the same moment join one run", SimultaneousStartsJoinOneRun),
        new("two scripts on the same records keep each other's work", TwoScriptsAtOnce),
        new("several processes share one run", SeveralProcessesShareOneRun),
        new("an empty source is refused", EmptySourceIsRefused),
        new("a plan with a gap is refused", PlanWithGapIsRefused),
        new("a script that reads the field it changes is refused", SelfDependentScriptIsRefused),
        new("another version cannot join a running run", OtherVersionCannotJoin),
        new("the speed limit is kept", SpeedLimitIsKept),
    ];

    private static async Task ChangesOnlyWantedField()
    {
        await using var world = await TestWorld.Create(137);
        var run = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        Expect.Equal(RunState.Passed, run.State, "state");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task SecondRunChangesNothing()
    {
        await using var world = await TestWorld.Create(60);
        var script = world.CreateScript(TestWorld.FillCountry());
        await world.RunToEnd(script);
        var counts = (await world.ReportOn(await world.RunToEnd(script))).CountsOf(RunPhase.Work);
        Expect.Equal(0, counts.Written, "written records");
        Expect.Equal(60, counts.AlreadyRight, "records that were already right");
    }

    private static async Task FilteredRecordsStay()
    {
        await using var world = await TestWorld.Create(90);
        var definition = TestWorld.FillCountry();
        definition.IsWanted = order => order.Kind == "web";
        await world.RunToEnd(world.CreateScript(definition));
        await Verify.EveryOrderIs(world, order => order.Kind == "web" ? Verify.WithCountry(order) : order);
    }

    private static async Task TwoFiltersBothCount()
    {
        await using var world = await TestWorld.Create(90);
        var definition = TestWorld.Define(flow => flow.Where(order => order.Kind == "web").Where(order => order.OrderId > 300).Set(order => order.Risk, RiskOf));
        await world.RunToEnd(world.CreateScript(definition));
        await Verify.EveryOrderIs(world, order => order is { Kind: "web", OrderId: > 300 } ? order with { Risk = RiskOf(order) } : order);
    }

    private static async Task JoinedFilterStopsEarly()
    {
        await using var world = await TestWorld.Create(90);
        var customers = Connections.Database("crm").Table<Customer>("CUSTOMERS");
        var definition = Reflow.Table<Order>("ORDERS")
            .Join(customers, order => order.CustomerId)
            .Where((_, customer) => customer.Country == "IL")
            .Join(customers, (_, customer) => customer.Country == "IL" ? customer.CustomerId : throw new TestFailedException("only wanted records should be joined further"))
            .Set(order => order.Country, (_, customer, _) => customer.Country)
            .Definition;
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(definition))).State, "state");
        Expect.That(world.OriginalOrders.Values.Any(order => MadeUpData.CountryOf(order.CustomerId) == "IL") && world.OriginalOrders.Values.Any(order => MadeUpData.CountryOf(order.CustomerId) != "IL"), "orders of both kinds");
        await Verify.EveryOrderIs(world, order => MadeUpData.CountryOf(order.CustomerId) == "IL" ? Verify.WithCountry(order) : order);
    }

    private static async Task EveryRecordHasOneOutcome()
    {
        await using var world = await TestWorld.Create(95);
        await world.Index.Remove("100");
        var definition = TestWorld.FillCountry();
        definition.IsWanted = order => order.Kind == "web" || order.OrderId == 100;
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(definition)));
        var counts = report.CountsOf(RunPhase.Work);
        Expect.Equal(95, counts.Read, "read records");
        Expect.Equal(1, counts.Missing, "missing records");
        Expect.That(counts.EveryRecordHasOneOutcome, "the outcomes to add up");
        Expect.Equal(AttentionState.OnlyReported, report.FirstItems.Single(item => item.RecordId == "100").State, "state of the missing record");
        Expect.Equal(RunState.Passed, report.Run.State, "state");
    }

    private static async Task TwoScriptsAtOnce()
    {
        await using var world = await TestWorld.Create(200);
        var country = world.CreateScript(TestWorld.FillCountry());
        var risk = world.CreateScript(TestWorld.Define(flow => flow.Set(order => order.Risk, RiskOf)), name: "orders-risk");
        var runs = await Task.WhenAll(Task.Run(() => world.RunToEnd(country)), Task.Run(() => world.RunToEnd(risk)));
        Expect.That(runs.All(run => run.State == RunState.Passed), "both runs to pass");
        await Verify.EveryOrderIs(world, order => Verify.WithCountry(order) with { Risk = RiskOf(order) });
    }

    private static async Task SeveralProcessesShareOneRun()
    {
        await using var world = await TestWorld.Create(300);
        var script = world.CreateScript(TestWorld.FillCountry());
        var run = await world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => world.CreateEngine(script).WorkOn(run, CancellationToken.None))));
        Expect.Equal(300, (await world.ReportOn(run)).CountsOf(RunPhase.Work).Read, "records read by all processes together");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task SimultaneousStartsJoinOneRun()
    {
        await using var world = await TestWorld.Create(60);
        var script = world.CreateScript(TestWorld.FillCountry());
        var runs = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None))));
        Expect.Equal(1, runs.Select(run => run.Id).Distinct().Count(), "number of runs");
    }

    private static async Task EmptySourceIsRefused()
    {
        await using var world = await TestWorld.Create(0);
        await Expect.Throws<UserDecisionNeededException>(() => world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
    }

    private static async Task PlanWithGapIsRefused()
    {
        var plan = new SourcePlan([new KeyRange(null, "10"), new KeyRange("20", null)], 30);
        await Expect.Throws<InvalidOperationException>(() => { plan.EnsureCovers(KeyRange.Everything); return Task.CompletedTask; });
    }

    private static async Task SelfDependentScriptIsRefused()
    {
        await using var world = await TestWorld.Create(30);
        var script = world.CreateScript(TestWorld.Define(flow => flow.Set(order => order.Amount, order => order.Amount / 100)));
        await Expect.Throws<UserDecisionNeededException>(() => world.RunToEnd(script));
        await Verify.NothingChanged(world);
    }

    private static async Task OtherVersionCannotJoin()
    {
        await using var world = await TestWorld.Create(30);
        await world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var newer = world.CreateEngine(world.CreateScript(TestWorld.FillCountry(), "version 2"));
        await Expect.Throws<UserDecisionNeededException>(() => newer.OpenOrJoin(new RunRequest(), CancellationToken.None));
    }

    private static async Task SpeedLimitIsKept()
    {
        await using var world = await TestWorld.Create(200);
        var started = DateTime.UtcNow;
        await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()), TestWorld.QuickSettings with { MaxRecordsPerSecond = 400 });
        var seconds = (DateTime.UtcNow - started).TotalSeconds;
        Expect.That(seconds >= 0.8, $"400 reads at 400 per second to take about a second, but it took {seconds:N2}");
    }

    private static string RiskOf(Order order) => order.Amount > 500 ? "high" : "normal";
}
