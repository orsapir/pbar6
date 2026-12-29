using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Planning;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Rehearsing;
using Pbar6.Core.Runs;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Running;

public static class RehearsalTests
{
    private const int OrderCount = 400;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a rehearsal writes nothing and says what would change", WritesNothing),
        new("a rehearsal takes records from everywhere", TakesRecordsFromEverywhere),
        new("a rehearsal finds failures, empty values and unknown formats", FindsProblems),
        new("a small first run touches only the first records, and the full run does the rest", SmallFirstRun),
        new("a small first run can be undone", SmallFirstRunCanBeUndone),
    ];

    private static async Task WritesNothing()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var report = await world.CreateServices(world.CreateScript(TestWorld.FillCountry())).GetRequiredService<Rehearsal>().Rehearse(100, CancellationToken.None);
        Expect.Equal((100L, (long)OrderCount, 100L), (report.Records, report.SourceRecords, report.CountOf(Verdict.NeedsChange)), "records, source records and changes");
        var country = report.Fields.Single(field => field is { Target: "search", Name: "country" });
        Expect.Equal((100L, 100L, 0L), (country.Changed, country.Filled, country.Emptied), "changed, filled and emptied countries");
        await Verify.NothingChanged(world);
    }

    private static async Task TakesRecordsFromEverywhere()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var source = world.CreateScript(TestWorld.FillCountry()).Source;
        var plan = await source.PlanRanges(KeyRange.Everything, 10, CancellationToken.None);
        var ids = new List<long>();
        await foreach (var page in new SourceSampler(source, TestWorld.QuickSettings).ReadFromEverywhere(plan, 60, CancellationToken.None)) ids.AddRange(page.Select(record => long.Parse(record.Id)));
        Expect.Equal(60, ids.Distinct().Count(), "different records");
        for (var part = 0; part < 4; part++) Expect.That(ids.Any(id => id > part * OrderCount * 10 / 4 && id <= (part + 1) * OrderCount * 10 / 4), $"records from part {part + 1} of 4");
    }

    private static async Task FindsProblems()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var definition = TestWorld.Define(flow => flow.Set(order => order.Note, order => (order.OrderId / 10 % 4) switch { 0 => throw new InvalidOperationException($"no note for {order.OrderId}"), 1 => null, _ => "ok" }));
        var report = await world.CreateServices(world.CreateScript(definition)).GetRequiredService<Rehearsal>().Rehearse(OrderCount, CancellationToken.None);
        var failure = report.Failures.Single();
        Expect.Equal(100L, failure.Count, "failures of one kind");
        Expect.That(report.Fields.All(field => field.Emptied > 0), "emptied notes to be counted");
        await Verify.NothingChanged(world);
    }

    private static async Task SmallFirstRun()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        var first = await RunFirst(world, 30);
        Expect.Equal(RunState.Passed, first.State, "state of the small run");
        var orders = await world.ReadOrders();
        Expect.Equal(30, orders.Values.Count(order => order.Country is not null), "changed orders");
        Expect.That(orders["300"].Country is not null && orders["310"].Country is null, "only the first 30 orders to change");

        var full = await world.RunToEnd(script);
        var report = await world.ReportOn(full);
        Expect.Equal((RunState.Passed, 30L, OrderCount - 30L), (full.State, report.CountsOf(RunPhase.Work).AlreadyRight, report.CountsOf(RunPhase.Work).Written), "state, already right and written");
        await Verify.EveryOrderIs(world, Verify.WithCountry);
    }

    private static async Task SmallFirstRunCanBeUndone()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await RunFirst(world, 30);
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()))).State, "state");
        await Verify.NothingChanged(world);
    }

    private static async Task<RunInfo> RunFirst(TestWorld world, int records)
    {
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()));
        return await engine.WorkOn(await engine.OpenOrJoin(TestWorld.KeepingOldValues with { FirstRecords = records }, CancellationToken.None), CancellationToken.None);
    }
}
