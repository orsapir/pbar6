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
        new("the speed follows the load of the database", SpeedFollowsLoad),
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
        var normal = governor.Decide([LoadLevel.Calm]);
        Expect.That(governor.Decide([LoadLevel.Calm]) > normal, "more speed while the database is calm");
        Expect.That(governor.Decide([LoadLevel.High, LoadLevel.Calm]) < normal * 1.2, "less speed when one database is busy");
        Expect.Equal(0, governor.Decide([LoadLevel.Critical]), "speed above the stop limit");
        Expect.Equal(0, governor.Decide([LoadLevel.High]), "speed until the load is below the first limit again");
        Expect.That(governor.Decide([LoadLevel.Calm]) > 0, "the run to go on when the database is calm again");
        return Task.CompletedTask;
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
