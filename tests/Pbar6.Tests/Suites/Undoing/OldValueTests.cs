using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Undoing;

public static class OldValueTests
{
    private const int OrderCount = 60;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a run keeps no old values when nobody asks for it, and says so at an undo", NothingIsKeptByDefault),
        new("keeping old values needs a person who accepts the cost", CostMustBeAccepted),
        new("a run that adds records leaves no saved values behind", AddedRecordsLeaveNothing),
        new("a run that is active can't begin to keep old values", ActiveRunStaysAsItIs),
    ];

    private static async Task NothingIsKeptByDefault()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var run = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        Expect.Equal((RunState.Passed, false, 0L), (run.State, run.KeepsOldValues, await CountSavedValues(world)), "state, old values and saved rows");
        await Verify.EveryCountryIsFilled(world);
        await Expect.Throws<UserDecisionNeededException>(() => world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, CancellationToken.None));
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state after the refused undo");
    }

    private static async Task CostMustBeAccepted()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        var problem = await Expect.Throws<UserDecisionNeededException>(() => world.CreateEngine(script).OpenOrJoin(new RunRequest { KeepOldValues = true }, CancellationToken.None));
        Expect.That(problem.Message.Contains("EXPENSIVE") && problem.Message.Contains($"{OrderCount} records") && problem.Message.Contains("--accept-cost"), $"the cost and the way to accept it, but it says: {problem.Message}");
        Expect.That(await world.Storage.Runs.FindNewest(script.Name, CancellationToken.None) is null, "no run to be started");
        var run = await world.RunToEnd(script, keepOldValues: true);
        Expect.That(run.KeepsOldValues && await CountSavedValues(world) >= OrderCount, "an old value for each changed record");
    }

    private static async Task AddedRecordsLeaveNothing()
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var id in world.OriginalOrders.Keys.Take(OrderCount / 2)) await world.Index.Remove(id);
        var definition = TestWorld.FillCountry();
        definition.Mode = WriteMode.Upsert;
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(definition))).State, "state");
        Expect.Equal(OrderCount, (await world.ReadDocuments()).Count, "documents");
        Expect.Equal(0L, await CountSavedValues(world), "saved rows after the run");
    }

    private static async Task ActiveRunStaysAsItIs()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        await world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None);
        await Expect.Throws<UserDecisionNeededException>(() => world.CreateEngine(script).OpenOrJoin(TestWorld.KeepingOldValues, CancellationToken.None));
    }

    private static Task<long> CountSavedValues(TestWorld world) => world.OrderDatabase.Query(session =>
        session.ReadNumber($"select count(*) from {MemoryTable.Name} where KIND = :kind", ("kind", MemoryKind.OldValues)), CancellationToken.None);
}
