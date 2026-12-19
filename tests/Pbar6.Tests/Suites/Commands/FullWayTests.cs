using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;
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

namespace Pbar6.Tests.Suites.Commands;

public static class FullWayTests
{
    private const int OrderCount = 120;

    private static readonly RunRequest SmallFirst = new(FirstRecords: 20);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("run --full tries, rehearses, does a small run and then everything", GoesTheWholeWay),
        new("run --full stops before any change when a record fails", StopsAtProblem),
        new("run --full waits for a person in production after the small run", WaitsInProduction),
        new("run --full does not mix with an active run, and needs no second run for few records", KnowsWhenNotToGoOn),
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

    private static async Task<(int ExitCode, string Shown)> Go(TestWorld world, FlowDefinition<Order> definition, RunRequest request, bool isProduction = false)
    {
        var output = new RecordedOutput();
        var arguments = new CommandArguments(["run", "--full"]);
        var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = isProduction };
        var provider = world.CreateServices(world.CreateScript(definition));
        var finder = Make<RunFinder>(arguments);
        var gate = Make<ProductionGate>(settings, arguments);
        var progress = Make<ProgressLog>();
        var watcher = Make<RunWatcher>(progress, new ReportPrinter(output), WatchingPace.Usual, output);
        var worker = Make<RunWorker>(progress, watcher, arguments, new ReportPrinter(output), output);
        var starter = Make<RunStarter>(gate, worker, output);
        var way = Make<FullWay>(Make<TryCommand>(finder, arguments, output), Make<RehearseCommand>(Make<RehearsalPrinter>(output), arguments), starter, settings, output);
        return (await way.Go(request, CancellationToken.None), string.Join('\n', output.Lines));

        T Make<T>(params object[] parts) => ActivatorUtilities.CreateInstance<T>(provider, parts);
    }
}
