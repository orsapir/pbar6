using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Grafana;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Speed;

public static class SpeedTests
{
    private const string Dashboard = "https://grafana.example.com/d/orders-db/oracle?orgId=1&var-instance=ORDERS1&from=now-1h";

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a process finds the number of parallel batches that the database can take", FindsUsefulParallelism),
        new("a process with a full processor takes batches back", TakesBatchesBack),
        new("a dangerous batch waits until it is alone", DangerousBatchRunsAlone),
        new("a calm database gets a fixed step more, and a busy one gets half", SpeedFollowsLoad),
        new("a run goes on at half its speed after a pause, and never while the load is unknown", PauseEndsCarefully),
        new("the speed finds what a database can take and stays near it", SpeedFindsLimit),
        new("two runs on one database end up with the same speed", RunsShareFairly),
        new("Grafana panels are read with the variables of the link", GrafanaPanelsAreRead),
        new("an unknown load means slow and steady", UnknownLoadMeansSlow),
    ];

    private static Task FindsUsefulParallelism()
    {
        const int DatabaseCanTake = 20;
        var climber = new ParallelismClimber(2, 64);
        var parallelism = climber.Current;
        for (var round = 0; round < 12; round++) parallelism = climber.Observe(Math.Min(parallelism, DatabaseCanTake) * 1_000, 0.2);
        Expect.That(parallelism is >= DatabaseCanTake - 2 and <= 34, $"about {DatabaseCanTake} batches, but it is {parallelism}");
        return Task.CompletedTask;
    }

    private static Task TakesBatchesBack()
    {
        var climber = new ParallelismClimber(40, 64);
        Expect.That(climber.Observe(10_000, 0.99) < 40, "fewer batches");
        return Task.CompletedTask;
    }

    private static async Task DangerousBatchRunsAlone()
    {
        var gate = new BatchGate(4);
        var normal = await gate.EnterShared(CancellationToken.None);
        var dangerous = gate.EnterAlone(CancellationToken.None);
        var later = gate.EnterShared(CancellationToken.None);
        await Task.Delay(20);
        Expect.That(!dangerous.IsCompleted && !later.IsCompleted, "both to wait for the normal batch");
        normal.Dispose();
        var alone = await dangerous;
        await Task.Delay(20);
        Expect.That(!later.IsCompleted, "the later batch to wait for the dangerous one");
        alone.Dispose();
        (await later).Dispose();
    }

    private static Task SpeedFollowsLoad()
    {
        var governor = new SpeedGovernor(10_000);
        ExpectSpeeds(governor, LoadLevel.Calm, 5_500, 6_000);
        Expect.Equal(3_000, governor.Decide([LoadLevel.Calm, LoadLevel.High]), "speed when one of two databases is busy");
        ExpectSpeeds(governor, LoadLevel.High, 3_000, 1_500, 1_500, 750);
        ExpectSpeeds(governor, LoadLevel.Calm, 1_250);
        ExpectSpeeds(governor, LoadLevel.High, 625);
        for (var check = 0; check < 30; check++) governor.Decide([LoadLevel.Calm]);
        ExpectSpeeds(governor, LoadLevel.Calm, 10_000);
        return Task.CompletedTask;
    }

    private static Task PauseEndsCarefully()
    {
        var governor = new SpeedGovernor(10_000);
        ExpectSpeeds(governor, LoadLevel.Calm, 5_500, 6_000);
        ExpectSpeeds(governor, LoadLevel.Critical, 0, 0);
        ExpectSpeeds(governor, LoadLevel.High, 0);
        ExpectSpeeds(governor, LoadLevel.Unknown, 0);
        ExpectSpeeds(governor, LoadLevel.Calm, 3_000, 3_500);
        ExpectSpeeds(governor, LoadLevel.Unknown, 1_000);
        ExpectSpeeds(governor, LoadLevel.Calm, 1_500);
        return Task.CompletedTask;
    }

    private static Task SpeedFindsLimit()
    {
        const int DatabaseCanTake = 6_000;
        var governor = new SpeedGovernor(10_000);
        var speed = 0.0;
        var speeds = new List<double>();
        for (var check = 0; check < 200; check++) speeds.Add(speed = governor.Decide([LevelOf(speed, DatabaseCanTake)]));
        Expect.That(speeds.Max() <= DatabaseCanTake * 1.1, $"at most 10% above {DatabaseCanTake}, but it reached {speeds.Max():N0}");
        Expect.That(speeds.Average() >= DatabaseCanTake * 0.6, $"most of {DatabaseCanTake} to be used, but it was {speeds.Average():N0}");
        return Task.CompletedTask;
    }

    private static Task RunsShareFairly()
    {
        const int DatabaseCanTake = 8_000;
        var (early, late) = (new SpeedGovernor(10_000), new SpeedGovernor(10_000));
        for (var check = 0; check < 5; check++) early.Decide([LoadLevel.Calm]);
        var (fast, slow) = (early.Decide([LoadLevel.Calm]), late.Decide([LoadLevel.Unknown]));
        Expect.That(fast > slow * 5, $"very different speeds at the start, but they are {fast:N0} and {slow:N0}");
        for (var check = 0; check < 200; check++)
        {
            var level = LevelOf(fast + slow, DatabaseCanTake);
            (fast, slow) = (early.Decide([level]), late.Decide([level]));
        }
        Expect.That(fast < slow * 1.05, $"nearly the same speed, but they are {fast:N0} and {slow:N0}");
        return Task.CompletedTask;
    }

    private static LoadLevel LevelOf(double recordsPerSecond, int databaseCanTake) => recordsPerSecond > databaseCanTake ? LoadLevel.High : LoadLevel.Calm;

    private static void ExpectSpeeds(SpeedGovernor governor, LoadLevel level, params double[] expected)
    {
        foreach (var speed in expected) Expect.Equal(speed, governor.Decide([level]), $"speed when the load is {level}");
    }

    private static async Task GrafanaPanelsAreRead()
    {
        var askedQuery = "";
        var signal = CreateSignal(request =>
        {
            if (request.Method == HttpMethod.Post) askedQuery = request.Content!.ReadAsStringAsync().Result;
            return request.Method == HttpMethod.Get
                ? """{ "dashboard": { "panels": [ { "type": "row", "panels": [ { "title": "CPU usage", "datasource": { "uid": "prom" }, "targets": [ { "refId": "A", "expr": "cpu{instance=\"$instance\"}" } ] } ] } ] } }"""
                : """{ "results": { "A": { "frames": [ { "data": { "values": [ [1, 2, 3], [40.5, 77.5, null] ] } } ] } } }""";
        });
        Expect.Equal(LoadLevel.High, await signal.Read(CancellationToken.None), "level of 77.5 with limits 70 and 85");
        Expect.That(askedQuery.Contains("ORDERS1") && askedQuery.Contains("prom"), $"the query to name the instance and the data source, but it was {askedQuery}");
    }

    private static async Task UnknownLoadMeansSlow()
    {
        var limiter = new SpeedLimiter(1_000_000);
        var follower = new LoadFollower([new MadeUpSignals(CreateSignal(_ => throw new HttpRequestException("Grafana is down")))], new SpeedGovernor(1_000), limiter, NullLogger<LoadFollower>.Instance, new ExecutionSettings { MaxRecordsPerSecond = 1_000 });
        using var stopping = new CancellationTokenSource();
        var following = follower.Accompany(stopping.Token);
        await Task.Delay(50);
        var started = DateTime.UtcNow;
        await limiter.WaitFor(20, CancellationToken.None);
        var seconds = (DateTime.UtcNow - started).TotalSeconds;
        await stopping.CancelAsync();
        await Expect.Throws<OperationCanceledException>(() => following);
        Expect.That(seconds is > 0.15 and < 1, $"20 records at a tenth of 1,000 per second to take 0.2 seconds, but it took {seconds:N2}");
    }

    private static GrafanaLoadSignal CreateSignal(Func<HttpRequestMessage, string> answer)
    {
        var link = DashboardLink.Parse(Dashboard);
        Expect.Equal("orders-db", link.DashboardId, "dashboard");
        return new GrafanaLoadSignal("orders-db", new GrafanaClient(new HttpClient(new AnsweringHandler(answer)) { BaseAddress = link.Server }, link), [new PanelLimit("CPU usage", 70, 85)]);
    }
}
