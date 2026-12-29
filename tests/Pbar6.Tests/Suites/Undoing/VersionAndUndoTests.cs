using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Undoing;

public static class VersionAndUndoTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a fixed script repairs what the first version did wrong", FixedScriptRepairsEverything),
        new("without old values, a fixed script still corrects everything that it writes", FixedScriptCorrectsWhatItWrites),
        new("undo brings back the state before the run, also after a fix", UndoBringsBackOriginalState),
        new("undo keeps later live changes", UndoKeepsLiveChanges),
        new("a forgotten run has no saved values left and refuses an undo", ForgottenRunRefusesUndo),
    ];

    private static async Task FixedScriptRepairsEverything()
    {
        await using var world = await TestWorld.Create(160);
        await RunWrongThenFixedVersion(world);
        await Verify.EveryOrderIs(world, order => order.Kind == "web" ? Verify.WithCountry(order) : order);
    }

    private static async Task FixedScriptCorrectsWhatItWrites()
    {
        await using var world = await TestWorld.Create(160);
        await RunWrongThenFixedVersion(world, keepOldValues: false);
        var orders = await world.ReadOrders();
        foreach (var order in world.OriginalOrders.Values.Where(order => order.Kind == "web")) Expect.Equal(Verify.WithCountry(order), orders[order.OrderId.ToString()], $"order {order.OrderId}");
    }

    private static async Task UndoBringsBackOriginalState()
    {
        await using var world = await TestWorld.Create(160);
        await Undo(world, await RunWrongThenFixedVersion(world));
        await Verify.NothingChanged(world);
    }

    private static async Task UndoKeepsLiveChanges()
    {
        await using var world = await TestWorld.Create(60);
        var run = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()), keepOldValues: true);
        var changed = world.OriginalOrders["250"] with { Country = "live" };
        await world.Tables.Save(changed, CancellationToken.None);
        await Undo(world, run);
        var orders = await world.ReadOrders();
        Expect.Equal("live", orders["250"].Country, "country changed by live data");
        Expect.Equal(null, orders["240"].Country, "country of the other orders");
    }

    private static async Task ForgottenRunRefusesUndo()
    {
        await using var world = await TestWorld.Create(120);
        var run = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()), keepOldValues: true);
        Expect.That(await world.Storage.Cleaner.ForgetOldValues(run.Id, CancellationToken.None) >= 120, "a saved value for each changed record");
        Expect.Equal(0L, await world.Storage.Cleaner.ForgetOldValues(run.Id, CancellationToken.None), "values left");
        await Expect.Throws<UserDecisionNeededException>(() => world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None));
    }

    private static async Task<RunInfo> RunWrongThenFixedVersion(TestWorld world, bool keepOldValues = true)
    {
        var wrong = TestWorld.FillCountry();
        var rule = wrong.Rules.Single();
        wrong.Rules[0] = rule with { ComputeValues = (order, joined) => (order.OrderId / 10 % 10) switch { 3 => throw new InvalidOperationException("made-up failure"), 7 => ["wrong"], _ => rule.ComputeValues(order, joined) } };
        var run = await world.RunToEnd(world.CreateScript(wrong), TestWorld.QuickSettings with { OpenRecordsBeforeStop = 1_000 }, keepOldValues: keepOldValues);
        Expect.Equal(RunState.NeedsDecision, run.State, "state of the wrong version");

        var corrected = TestWorld.FillCountry();
        corrected.IsWanted = order => order.Kind == "web";
        await world.Storage.Control.ChangeVersion(run.Id, "version 2", CancellationToken.None);
        run = await world.RunToEnd(world.CreateScript(corrected, "version 2"));
        Expect.Equal(RunState.Passed, run.State, "state of the fixed version");
        return run;
    }

    private static async Task Undo(TestWorld world, RunInfo run)
    {
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry(), run.ScriptVersion))).State, "state after undo");
    }
}
