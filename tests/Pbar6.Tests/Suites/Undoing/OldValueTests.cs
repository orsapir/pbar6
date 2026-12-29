using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Configuration;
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
        new("undo is turned off, until the settings of a place allow it", UndoIsTurnedOff),
        new("a run shows the first records that it changed, with old and new values", ChangesAreShown),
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
        await Expect.Throws<UserDecisionNeededException>(() => world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None));
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state after the refused undo");
    }

    private static async Task UndoIsTurnedOff()
    {
        Expect.That(!new ExecutionConfiguration().ToExecutionSettings().AllowUndo && new ExecutionConfiguration { AllowUndo = true }.ToExecutionSettings().AllowUndo, "undo to be off without the setting, and on with it");
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        var problem = await Expect.Throws<UserDecisionNeededException>(() => world.CreateEngine(script, TestWorld.QuickSettings with { AllowUndo = false }).OpenOrJoin(TestWorld.KeepingOldValues, CancellationToken.None));
        Expect.That(problem.Message.Contains("Undo is turned off") && problem.Message.Contains("run it again"), $"what to do instead, but it says: {problem.Message}");
        Expect.That(await world.Storage.Runs.FindNewest(script.Name, CancellationToken.None) is null, "no run to be started");
    }

    private static async Task ChangesAreShown()
    {
        await using var world = await TestWorld.Create(OrderCount);
        using var log = new RememberingLog();
        var engine = world.CreateServices(world.CreateScript(TestWorld.FillCountry()), log: log).GetRequiredService<ReflowEngine>();
        await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(FirstRecords: 12), CancellationToken.None), CancellationToken.None);
        var changed = log.Lines.Where(line => line.StartsWith("Changed record", StringComparison.Ordinal)).ToList();
        Expect.Equal(10, changed.Count, "records that are shown");
        foreach (var (id, document) in (await world.ReadDocuments()).Where(document => changed.Any(line => line.StartsWith($"Changed record {document.Key}.", StringComparison.Ordinal))))
            Expect.That(changed.Single(line => line.StartsWith($"Changed record {id}.", StringComparison.Ordinal)).Contains($"search: country empty -> {document["country"]!.ToJsonString()}. orders-db: COUNTRY empty -> "), $"old and new values of {id}, but it says: {changed[0]}");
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

    private sealed class RememberingLog : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Lines { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Lines.Enqueue(formatter(state, exception));

        public void Dispose() => Lines.Clear();
    }

    private static Task<long> CountSavedValues(TestWorld world) => world.OrderDatabase.Query(session =>
        session.ReadNumber($"select count(*) from {MemoryTable.Name} where KIND = :kind", ("kind", MemoryKind.OldValues)), CancellationToken.None);
}
