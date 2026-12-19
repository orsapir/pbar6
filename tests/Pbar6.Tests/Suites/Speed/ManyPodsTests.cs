using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Speed;

public static class ManyPodsTests
{
    private const int OrderCount = 3_000;
    private const int Pods = 4;
    private const int HighestSpeed = 600;

    private static readonly ExecutionSettings Settings = TestWorld.QuickSettings with
    {
        MaxRecordsPerSecond = HighestSpeed,
        LoadInterval = TimeSpan.FromMilliseconds(100),
        Lease = TimeSpan.FromSeconds(2),
        RecordsPerChunk = 100,
        RecordsPerBatch = 5,
    };

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new($"{Pods} pods share one speed, stand still while a database is busy, and go on by themselves", PodsRestTogether),
    ];

    private static async Task PodsRestTogether()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var load = new SwitchableLoad();
        var engines = Enumerable.Range(0, Pods).Select(_ => world.CreateEngine(new AssembledScript(world.CreateScript(TestWorld.FillCountry())), Settings, new SilentObserver(), load)).ToList();
        var run = await engines[0].OpenOrJoin(new RunRequest(), CancellationToken.None);
        var pods = engines.Select(engine => engine.WorkOn(run, CancellationToken.None)).ToList();

        await Task.Delay(TimeSpan.FromSeconds(1.5));
        var beforeMeasuring = await CountRead(world, run);
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        var recordsPerSecond = (await CountRead(world, run) - beforeMeasuring) / 1.5;
        Expect.That(recordsPerSecond is > 0 and < HighestSpeed * 1.3, $"all pods together to stay near {HighestSpeed} records per second, but they did {recordsPerSecond:N0}");

        load.ChangeTo(LoadLevel.Critical);
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        var whenResting = await CountRead(world, run);
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        Expect.Equal(whenResting, await CountRead(world, run), "records read after the pods rest for longer than a lease");
        Expect.That(whenResting < OrderCount && pods.All(pod => !pod.IsCompleted), "every pod to stay alive with work left");
        Expect.Equal(Pods, (await world.ReportOn(run)).LiveProcesses, "pods that are still seen");

        load.ChangeTo(LoadLevel.Calm);
        foreach (var finished in await Task.WhenAll(pods)) Expect.Equal(RunState.Passed, finished.State, "state");
        var documents = await world.ReadDocuments();
        Expect.That(documents.Values.All(document => document["country"] is not null), "every document to be done");
    }

    private static async Task<long> CountRead(TestWorld world, RunInfo run) => (await world.ReportOn(run)).CountsOf(RunPhase.Work).Read;
}
