using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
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
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Commands;

public static class FullWayTests
{
    private const int OrderCount = 120;

    private static readonly RunRequest SmallFirst = new(FirstRecords: 20);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("run --full tries, rehearses, does a small run and then everything", GoesTheWholeWay),
        new("run --full says how many tasks it has, and that many are better in OpenShift", TasksAreCounted),
        new("run --full stops before any change when a record fails", StopsAtProblem),
        new("run --full says at the very beginning that the whole run would be large", LargeRunIsSaidFirst),
        new("run --full waits for a person in production after the small run", WaitsInProduction),
        new("run --full does not mix with an active run, and needs no second run for few records", KnowsWhenNotToGoOn),
        new("run --full can undo the small run too when old values are kept", SmallRunCanBeUndone),
        new("run --full with a name goes on after its process died", GoesOnAfterDeath),
        new("several pods go the whole way of run --full together", PodsGoTogether),
        new("a small run of no records is refused", NoRecordsAreRefused),
        new("in production, a small run that changed nothing does not open the way for the whole run", SmallRunMustChangeSomething),
    ];

    private static async Task GoesTheWholeWay()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (exitCode, shown) = await Go(world, TestWorld.FillCountry(), SmallFirst);
        Expect.Equal(ExitCode.Success, exitCode, $"exit code of {shown}");
        Expect.That(Enumerable.Range(1, 4).All(step => shown.Contains($"Step {step} of 4")), $"four steps, but it shows: {shown}");
        await Verify.EveryCountryIsFilled(world);
        Expect.Equal(OrderCount, (int)(await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None))!.RecordCount, "records of the last run");
    }

    private static async Task TasksAreCounted()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (_, few) = await Go(world, TestWorld.FillCountry(), SmallFirst, isProduction: true);
        Expect.That(few.Contains($"A run reads all {OrderCount} records, in 6 tasks.") && !few.Contains("a lot for one computer"), $"six tasks without a suggestion, but it shows: {few}");
        var (_, many) = await Go(world, TestWorld.FillCountry(), SmallFirst with { StartNew = true }, isProduction: true, deployAbove: 5);
        Expect.Equal(1, many.Split("6 tasks are a lot for one computer").Length - 1, $"suggestions before the small run, which is no reason for one, in: {many}");
    }

    private static async Task StopsAtProblem()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var broken = TestWorld.FillCountry();
        var rule = broken.Rules.Single();
        broken.Rules[0] = rule with { ComputeValues = (order, joined) => order.OrderId == 1_000 ? throw new InvalidOperationException("made-up failure") : rule.ComputeValues(order, joined) };
        var (exitCode, shown) = await Go(world, broken, SmallFirst);
        Expect.That(exitCode != ExitCode.Success && shown.Contains("STOPPED after rehearse"), $"a stop after the rehearsal, but it shows: {shown}");
        await Verify.NothingChanged(world);
    }

    private static async Task LargeRunIsSaidFirst()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Go(world, TestWorld.FillCountry(), SmallFirst, askAbove: OrderCount - 1));
        Expect.That(problem.Message.Contains($"reads {OrderCount} records in about 6 tasks"), $"the size, but it says: {problem.Message}");
        await Verify.NothingChanged(world);
        var (exitCode, shown) = await Go(world, TestWorld.FillCountry(), SmallFirst with { SizeIsAccepted = true }, askAbove: OrderCount - 1);
        Expect.Equal(ExitCode.Success, exitCode, $"exit code after a yes of {shown}");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task WaitsInProduction()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (exitCode, shown) = await Go(world, TestWorld.FillCountry(), SmallFirst, isProduction: true);
        Expect.That(exitCode == ExitCode.NeedsDecision && shown.Contains("waits for a person") && !shown.Contains("Step 4"), $"a stop after the small run, but it shows: {shown}");
        Expect.Equal(20, (await world.ReadOrders()).Values.Count(order => order.Country is not null), "changed orders");
    }

    private static async Task KnowsWhenNotToGoOn()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var (exitCode, shown) = await Go(world, TestWorld.FillCountry(), new RunRequest());
        Expect.That(exitCode == ExitCode.Success && shown.Contains("already done everything") && !shown.Contains("Step 4"), $"no second run, but it shows: {shown}");
        await world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Go(world, TestWorld.FillCountry(), SmallFirst));
        Expect.That(problem.Message.Contains("still working"), $"the active run, but it says: {problem.Message}");
    }

    private static async Task SmallRunCanBeUndone()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await Go(world, TestWorld.FillCountry(), TestWorld.KeepingOldValues with { FirstRecords = 20 }, isProduction: true);
        var run = await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None);
        Expect.That(run!.KeepsOldValues, "the small run to keep old values");
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: false, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()))).State, "state after undo");
        await Verify.NothingChanged(world);
    }

    private static async Task GoesOnAfterDeath()
    {
        foreach (var (writesBefore, runThatDies) in new[] { (1, "whole-way-small"), (11, "whole-way") })
        {
            await using var world = await TestWorld.Create(OrderCount);
            var request = SmallFirst with { Name = "whole-way" };
            await Expect.Throws<ProcessDiedException>(() => Go(world, TestWorld.FillCountry(), request, observer: new ActionAtFirst(ExecutionPoint.AfterWrite, () => throw new ProcessDiedException(), writesBefore)));
            Expect.Equal(runThatDies, (await world.Storage.Runs.FindActive("orders-country", CancellationToken.None)).Single().Name, "run that lost its process");
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Go(world, TestWorld.FillCountry(), request with { Name = "another" }));
            Expect.That(problem.Message.Contains("still working"), $"another name to be refused, but it says: {problem.Message}");
            var (exitCode, shown) = await Go(world, TestWorld.FillCountry(), request);
            Expect.Equal(ExitCode.Success, exitCode, $"exit code of {shown}");
            await ExpectTwoRuns(world);
        }
    }

    private static async Task PodsGoTogether()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var pods = await Task.WhenAll(Enumerable.Range(1, 3).Select(_ => Go(world, TestWorld.FillCountry(), SmallFirst with { Name = "whole-way" })));
        foreach (var (exitCode, shown) in pods) Expect.Equal(ExitCode.Success, exitCode, $"exit code of {shown}");
        await ExpectTwoRuns(world);
    }

    private static async Task ExpectTwoRuns(TestWorld world)
    {
        await Verify.EveryCountryIsFilled(world);
        foreach (var name in new[] { "whole-way-small", "whole-way" }) Expect.Equal(RunState.Passed, (await world.Storage.Runs.FindByName(name, CancellationToken.None))?.State, $"state of {name}");
        Expect.Equal("whole-way", (await world.Storage.Runs.FindNewest("orders-country", CancellationToken.None))!.Name, "newest run");
    }

    private static async Task NoRecordsAreRefused()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await Expect.Throws<UserDecisionNeededException>(() => Go(world, TestWorld.FillCountry(), new RunRequest(FirstRecords: 0), isProduction: true));
        await Verify.NothingChanged(world);
    }

    private static async Task SmallRunMustChangeSomething()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.RunToEnd(world.CreateScript(TestWorld.FillCountry(), name: "filled-before"));
        var script = world.CreateScript(TestWorld.FillCountry());
        var gate = ActivatorUtilities.CreateInstance<ProductionGate>(world.CreateServices(script), DescribePlace(isProduction: true), new CommandArguments(["run"]));
        await world.RunToEnd(script);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => gate.EnsureMayStart(new RunRequest(), CancellationToken.None));
        Expect.That(problem.Message.Contains("changed nothing"), $"the reason, but it says: {problem.Message}");
        await world.Tables.Save(world.OriginalOrders["250"], CancellationToken.None);
        await world.RunToEnd(script, startNew: true);
        await gate.EnsureMayStart(new RunRequest(), CancellationToken.None);
    }

    private static PlatformSettings DescribePlace(bool isProduction) => new() { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = isProduction };

    private static async Task<(int ExitCode, string Shown)> Go(TestWorld world, FlowDefinition<Order> definition, RunRequest request, bool isProduction = false, long askAbove = long.MaxValue, int deployAbove = 10, IExecutionObserver? observer = null)
    {
        var output = new RecordedOutput();
        var arguments = new CommandArguments(request.SizeIsAccepted ? ["run", "--full", "--accept-size"] : ["run", "--full"]);
        var settings = DescribePlace(isProduction);
        var provider = world.CreateServices(world.CreateScript(definition), TestWorld.QuickSettings with { AskAboveRecords = askAbove, DeployAboveTasks = deployAbove, Lease = TimeSpan.FromMilliseconds(400) }, observer);
        var finder = Make<RunFinder>(arguments);
        var gate = Make<ProductionGate>(settings, arguments);
        var progress = Make<ProgressLog>();
        var watcher = Make<RunWatcher>(progress, new ReportPrinter(output), WatchingPace.Usual, output);
        var worker = Make<RunWorker>(progress, watcher, arguments, new ReportPrinter(output), output);
        var advice = Make<DeployAdvice>(settings, new CommandStarter(false, false, "load", [], null), arguments, output);
        var starter = Make<RunStarter>(gate, worker, advice, output);
        var way = Make<FullWay>(Make<TryCommand>(finder, arguments, output), Make<RehearseCommand>(Make<RehearsalPrinter>(output), advice, request.Window, arguments), starter, settings, output);
        return (await way.Go(request, CancellationToken.None), string.Join('\n', output.Lines));

        T Make<T>(params object[] parts) => ActivatorUtilities.CreateInstance<T>(provider, parts);
    }
}
