using Pbar6.Core.Runs;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Running;

public static class AttentionTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("records the script cannot do stay open and block the run", FailedRecordsBlockTheRun),
        new("open records are solved by doing them again", RetrySolvesOpenRecords),
        new("a person can accept open records by name", PersonAcceptsOpenRecords),
        new("a run stops when too many records fail", TooManyFailuresStopTheRun),
        new("a record that exists in two indices needs a decision", DuplicateNeedsDecision),
    ];

    private static async Task FailedRecordsBlockTheRun()
    {
        await using var world = await TestWorld.Create(80);
        var run = await world.RunToEnd(world.CreateScript(FailFor(order => order.OrderId is 70 or 420)));
        var report = await world.ReportOn(run);
        Expect.Equal(RunState.NeedsDecision, run.State, "state");
        Expect.Equal(2, report.OpenItems, "open records");
        Expect.That(report.CountsOf(RunPhase.Work).EveryRecordHasOneOutcome, "the outcomes to add up");
        await Verify.EveryOrderIs(world, order => order.OrderId is 70 or 420 ? order : Verify.WithCountry(order));
    }

    private static async Task RetrySolvesOpenRecords()
    {
        await using var world = await TestWorld.Create(80);
        await world.ExecuteSql("update ORDERS set CUSTOMER_ID = 99999 where ORDER_ID in (70, 420)");
        var script = world.CreateScript(TestWorld.FillCountry());
        var run = await world.RunToEnd(script);
        Expect.Equal(RunState.NeedsDecision, run.State, "state before the retry");
        foreach (var id in (string[])["70", "420"]) await world.Tables.Save(world.OriginalOrders[id], CancellationToken.None);
        Expect.Equal(2, await world.Storage.Control.RetryOpenRecords(run.Id, mayDelete: false, CancellationToken.None), "records sent back");
        Expect.Equal(RunState.Passed, (await world.RunToEnd(script)).State, "state after the retry");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task PersonAcceptsOpenRecords()
    {
        await using var world = await TestWorld.Create(40);
        var run = await world.RunToEnd(world.CreateScript(FailFor(order => order.OrderId == 70)));
        await world.Storage.Control.AcceptOpenRecords(run.Id, "Dana", "the order is a duplicate", CancellationToken.None);
        var report = await world.ReportOn(run);
        Expect.Equal(RunState.Passed, report.Run.State, "state");
        Expect.Equal("Dana", report.FirstItems.Single().AcceptedBy, "person");
    }

    private static async Task TooManyFailuresStopTheRun()
    {
        await using var world = await TestWorld.Create(400);
        var run = await world.RunToEnd(world.CreateScript(FailFor(_ => true)), TestWorld.QuickSettings with { OpenRecordsBeforeStop = 20 });
        Expect.Equal(RunState.Stopped, run.State, "state");
        Expect.That((await world.ReportOn(run)).CountsOf(RunPhase.Work).Read < 200, "the run to stop early");
        await Verify.NothingChanged(world);
    }

    private static async Task DuplicateNeedsDecision()
    {
        await using var world = await TestWorld.Create(40);
        await world.Index.CreateIndex(world.Index.OlderIndex);
        await world.Index.Put(world.Index.OlderIndex, "70", OrderDocuments.ToOldDocument(world.OriginalOrders["70"]));
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.That(report.FirstItems.Single().Reason.Contains("two indices"), "a reason that names the two indices");
    }

    private static Scripting.Flows.FlowDefinition<Order> FailFor(Func<Order, bool> fails)
    {
        var definition = TestWorld.FillCountry();
        var rule = definition.Rules.Single();
        definition.Rules[0] = rule with { ComputeValues = (order, joined) => fails(order) ? throw new InvalidOperationException("made-up failure") : rule.ComputeValues(order, joined) };
        return definition;
    }
}
