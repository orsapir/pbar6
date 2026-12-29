using Pbar6.Core.Runs;
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Undoing;

public static class RepairTests
{
    private const int OrderCount = 160;
    private const int SmallRun = 10;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a repair that looks for the broken value keeps its result when old values are kept", ResultStays),
        new("undo of such a repair brings the broken value back", UndoBringsBrokenValueBack),
        new("a record that somebody else changed after the repair keeps the change of the other", OthersAreRespected),
        new("a small run holds as many records that the script wants as it was asked for", SmallRunHoldsWantedRecords),
    ];

    private static async Task ResultStays()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var report = await world.ReportOn(await Repair(world));
        Expect.Equal(RunState.Passed, report.Run.State, "state");
        Expect.Equal(0L, report.CountsOf(RunPhase.SecondPass).Written, "records written again in the second pass");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task UndoBringsBrokenValueBack()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await Repair(world);
        await Verify.EveryCountryIsFilled(world);
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(world.CreateScript(FillEmptyCountries()))).State, "state after undo");
        await Verify.NothingChanged(world);
    }

    private static async Task OthersAreRespected()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var changesOne = new ActionBeforeSecondPass(world, () => world.Tables.Save(world.OriginalOrders["250"] with { Country = "live" }, CancellationToken.None));
        var engine = world.CreateEngine(world.CreateScript(FillEmptyCountries()), observer: changesOne);
        var run = await engine.WorkOn(await engine.OpenOrJoin(TestWorld.KeepingOldValues, CancellationToken.None), CancellationToken.None);
        Expect.That(run.State is RunState.Passed or RunState.NeedsDecision, $"an end, but it is {run.State}");
        var orders = await world.ReadOrders();
        Expect.Equal("live", orders["250"].Country, "country that somebody else wrote");
        Expect.Equal(OrderCount, orders.Values.Count(order => order.Country is not null), "orders with a country");
    }

    private static async Task SmallRunHoldsWantedRecords()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var broken = world.OriginalOrders.Values.OrderByDescending(order => order.OrderId).Take(SmallRun * 2).Select(order => order.OrderId).ToHashSet();
        var definition = TestWorld.FillCountry();
        definition.IsWanted = order => broken.Contains(order.OrderId);
        var engine = world.CreateEngine(world.CreateScript(definition));
        await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(FirstRecords: SmallRun), CancellationToken.None), CancellationToken.None);
        var changed = (await world.ReadOrders()).Values.Where(order => order.Country is not null).Select(order => order.OrderId).ToList();
        Expect.Equal(SmallRun, changed.Count, "changed records after a small run");
        Expect.That(changed.All(broken.Contains), "only broken records to be changed");
    }

    private static Task<RunInfo> Repair(TestWorld world) => world.RunToEnd(world.CreateScript(FillEmptyCountries()), keepOldValues: true);

    private static FlowDefinition<Order> FillEmptyCountries()
    {
        var definition = TestWorld.FillCountry();
        definition.IsWanted = order => order.Country is null;
        return definition;
    }
}
