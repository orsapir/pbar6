using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Disturbances;
using Pbar6.Tests.World.Faults;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Damage;

public static class CrashTests
{
    private const int Processes = 3;
    private const double DeathShare = 0.01;
    private const double HangShare = 0.003;
    private const int DefaultRuns = 60;

    private static readonly TimeSpan ShortLease = TimeSpan.FromMilliseconds(500);
    private static readonly int Runs = int.Parse(Environment.GetEnvironmentVariable("PBAR6_CRASH_RUNS") ?? DefaultRuns.ToString());
    private static readonly int FirstSeed = int.Parse(Environment.GetEnvironmentVariable("PBAR6_CRASH_SEED") ?? "1");

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new($"{Runs} runs with dying processes and live traffic end with the right data", () => RepeatWithSeeds(WriteMode.UpdateExisting)),
        new($"{Runs} upserts with dying processes and live traffic bring back no deleted record, when they may delete", () => RepeatWithSeeds(WriteMode.Upsert, mayDelete: true)),
        new($"{Runs} upserts with dying processes and live traffic delete nothing, and show every record that is left over", () => RepeatWithSeeds(WriteMode.Upsert)),
        new("a record that kills its process is put aside", DangerousRecordIsPutAside),
    ];

    private static async Task RepeatWithSeeds(WriteMode mode, bool mayDelete = false)
    {
        for (var seed = FirstSeed; seed < FirstSeed + Runs; seed++)
        {
            foreach (var request in (RunRequest[])[TestWorld.KeepingOldValues, new RunRequest()])
            {
                try { await RunWithCrashes(mode, seed, request with { MayDelete = mayDelete }); }
                catch (TestFailedException problem) { throw new TestFailedException($"seed {seed}, {(request.KeepOldValues ? "with" : "without")} old values: {problem.Message}"); }
            }
        }
    }

    private static async Task RunWithCrashes(WriteMode mode, int seed, RunRequest request)
    {
        await using var world = await TestWorld.Create(60, seed);
        world.CutsByTime = seed % 2 == 0;
        var random = new Random(seed);
        if (mode == WriteMode.Upsert) foreach (var id in world.OriginalOrders.Keys.Where(_ => random.Next(6) == 0)) await world.Index.Remove(id);
        var definition = TestWorld.FillCountry();
        definition.Mode = mode;
        var script = world.CreateScript(definition);
        var run = await world.CreateEngine(script).OpenOrJoin(request, CancellationToken.None);

        var traffic = new LiveTraffic(world, new Random(seed + 1));
        var working = Task.WhenAll(Enumerable.Range(0, Processes).Select(number => RestartUntilRunEnds(world, script, run, new Random(seed * 100 + number), DeathShare, HangShare)));
        var flowing = traffic.FlowUntil(working);
        await working;
        await flowing;

        var report = await world.ReportOn(run);
        var leftovers = report.FirstItems.Where(item => item.State == AttentionState.Open && item.Reason.Contains(DeletePermission.Option)).Select(item => item.RecordId).ToHashSet();
        Expect.That(leftovers.Count == report.OpenItems && report.Run.State == (leftovers.Count == 0 ? RunState.Passed : RunState.NeedsDecision), $"the run to pass or to show what is left over, but it is {report.Run.State}: {report.Run.Reason} {string.Join("; ", report.FirstItems)}");
        Expect.That(leftovers.Count == 0 || (mode == WriteMode.Upsert && !request.MayDelete), $"nothing left over, but there is {string.Join(", ", leftovers)}");
        await ExpectRightData(world, traffic, mode, leftovers);
        if (request.KeepOldValues) await ExpectExactUndo(world, traffic, script, run);
    }

    private static async Task RestartUntilRunEnds(TestWorld world, ReflowScript script, RunInfo run, Random random, double deathShare, double hangShare)
    {
        var settings = TestWorld.QuickSettings with { Lease = ShortLease };
        while (true)
        {
            try
            {
                await world.CreateEngine(script, settings, new UnreliableProcess(random, deathShare, hangShare, ShortLease * 1.5)).WorkOn(run, CancellationToken.None);
                return;
            }
            catch (ProcessDiedException)
            {
                await Task.Delay(random.Next(1, 20));
            }
        }
    }

    private static async Task ExpectRightData(TestWorld world, LiveTraffic traffic, WriteMode mode, IReadOnlySet<string> leftovers)
    {
        var rows = await world.ReadOrders();
        var documents = await world.ReadDocuments();
        Expect.Equal(traffic.ExpectedOrders.Count, rows.Count, "number of rows");
        var cameBack = documents.Keys.Where(id => !traffic.ExpectedOrders.ContainsKey(id)).ToHashSet();
        Expect.That(cameBack.IsSubsetOf(leftovers), $"no deleted record to come back without a word, but the documents {string.Join(", ", cameBack)} are there, and the run shows {string.Join(", ", leftovers)}");
        if (mode == WriteMode.Upsert) Expect.Equal(traffic.ExpectedOrders.Count + cameBack.Count, documents.Count, "number of documents");
        foreach (var (id, order) in traffic.ExpectedOrders)
        {
            var expected = Verify.WithCountry(order);
            Expect.Equal(expected, rows[id], $"row {id}");
            foreach (var (name, value) in OrderDocuments.ToDocument(expected))
                Expect.That(JsonValues.AreSame(value, documents[id][name]), $"{name} of document {id} to be {value?.ToJsonString()}, but the document is {documents[id].ToJsonString()}");
        }
    }

    private static async Task ExpectExactUndo(TestWorld world, LiveTraffic traffic, ReflowScript script, RunInfo run)
    {
        await world.Storage.Control.StartUndo(run.Id, script.Version, mayDelete: true, CancellationToken.None);
        Expect.Equal(RunState.Undone, (await world.RunToEnd(script)).State, "state after undo");
        var rows = await world.ReadOrders();
        foreach (var id in world.OriginalOrders.Keys.Where(id => !traffic.TouchedIds.Contains(id)))
            Expect.Equal(world.OriginalOrders[id], rows[id], $"row {id} after undo");
    }

    private static async Task DangerousRecordIsPutAside()
    {
        await using var world = await TestWorld.Create(60);
        var script = world.CreateScript(TestWorld.FillCountry());
        var run = await world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None);
        await RestartUntilRunEnds(world, script with { Computation = new KillsProcessOnRecord(script.Computation, "250") }, run, new Random(1), 0, 0);
        var report = await world.ReportOn(run);
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal("250", string.Join(", ", report.FirstItems.Select(item => item.RecordId == "250" ? item.RecordId : $"{item.RecordId} ({item.Reason})")), "records put aside");
        await Verify.EveryOrderIs(world, order => order.OrderId == 250 ? order : Verify.WithCountry(order));
    }
}
