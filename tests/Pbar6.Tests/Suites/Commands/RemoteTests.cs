using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Commands.Running.Watching;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Web.Helping;
using Pbar6.Web.Monitoring.Views;

namespace Pbar6.Tests.Suites.Commands;

public static class RemoteTests
{
    private const string Place = "load";

    private static readonly ProgressView Nothing = new(0, 0, 0, 0, 0, 0, 0, 0);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("run --remote only watches while a pod does the work", PodsDoTheWork),
        new("run --remote says so when no pod can do the work", MissingPodsAreExplained),
        new("the same code has the same version on every computer", SameCodeHasSameVersion),
        new("a pod leaves no run alone and takes none twice", PodsSpreadOut),
    ];

    private static async Task PodsDoTheWork()
    {
        await using var world = await TestWorld.Create(100);
        var script = world.CreateScript(TestWorld.FillCountry());
        var run = await world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var (watching, output) = Watch(world, run, TimeSpan.FromSeconds(30));
        await Task.Delay(100);
        Expect.That(!watching.IsCompleted, "the computer to wait");
        await Verify.NothingChanged(world);
        await world.CreateEngine(script).WorkOn(run, CancellationToken.None);
        Expect.Equal(ExitCode.Success, await watching, "exit code");
        Expect.That(output.Lines.Any(line => line.Contains("PASSED")), $"the result, but it shows: {string.Join('\n', output.Lines)}");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task MissingPodsAreExplained()
    {
        await using var world = await TestWorld.Create(30);
        var run = await world.CreateEngine(world.CreateScript(TestWorld.FillCountry())).OpenOrJoin(new RunRequest(), CancellationToken.None);
        var (watching, output) = Watch(world, run, TimeSpan.FromMilliseconds(50));
        Expect.Equal(ExitCode.NeedsDecision, await watching, "exit code");
        Expect.That(output.Lines.Any(line => line.Contains("deploy the new image")), $"the reason, but it shows: {string.Join('\n', output.Lines)}");
        Expect.Equal(RunState.Running, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state of the run");
        await Verify.NothingChanged(world);
    }

    private static Task SameCodeHasSameVersion()
    {
        var sources = new[] { ("source/Program.cs", "one\n"), ("source/Rules/Names.cs", "two\n") };
        Expect.Equal(SourceFingerprint.Compute(sources), SourceFingerprint.Compute(sources), "version of the same code");
        Expect.That(SourceFingerprint.Compute(sources) != SourceFingerprint.Compute([sources[0], ("source/Rules/Names.cs", "three\n")]), "another version for other code");
        Expect.That(SourceFingerprint.Compute(sources) != SourceFingerprint.Compute([sources[0], ("source/Rules/Other.cs", "two\n")]), "another version for another file name");
        return Task.CompletedTask;
    }

    private static Task PodsSpreadOut()
    {
        var hand = new RunsInHand(_ => "v1");
        RunView[] newest = [Describe(1, 3), Describe(2, 1), Describe(3, 0), Describe(4, 0, "v2"), Describe(5, 0, state: RunState.Passed)];
        Expect.Equal(3L, hand.Take(Place, newest, onlyWithoutHelp: true)!.Id, "the run that nobody helps");
        Expect.That(hand.Take(Place, newest, onlyWithoutHelp: true) is null, "no second run without help");
        Expect.Equal(2L, hand.Take(Place, newest, onlyWithoutHelp: false)!.Id, "the run with the least help that is not in hand");
        hand.Release(Place, newest[2]);
        Expect.Equal(3L, hand.Take(Place, newest, onlyWithoutHelp: false)!.Id, "the run that was released");
        return Task.CompletedTask;
    }

    private static (Task<int> Watching, RecordedOutput Output) Watch(TestWorld world, RunInfo run, TimeSpan longestWait)
    {
        var output = new RecordedOutput();
        var provider = world.CreateServices(world.CreateScript(TestWorld.FillCountry()));
        var watcher = ActivatorUtilities.CreateInstance<RunWatcher>(provider, ActivatorUtilities.CreateInstance<ProgressLog>(provider), new ReportPrinter(output), new WatchingPace(TimeSpan.FromMilliseconds(20), longestWait), output);
        var worker = ActivatorUtilities.CreateInstance<RunWorker>(provider, watcher, ActivatorUtilities.CreateInstance<ProgressLog>(provider), new ReportPrinter(output), new CommandArguments(["run", "--remote"]), output);
        return (worker.WorkAndReport(run.Id, CancellationToken.None), output);
    }

    private static RunView Describe(long id, int processes, string version = "v1", RunState state = RunState.Running) => new(
        id, $"run-{id}", "orders", "orders", null, version, state, RunPhase.Work, null, 10, true, false, null, null, DateTimeOffset.UnixEpoch, null, Nothing, Nothing, Nothing, 0, 0, processes);
}
