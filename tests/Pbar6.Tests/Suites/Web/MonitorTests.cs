using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Sql.Storage.RunTables;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Monitoring.Views;

namespace Pbar6.Tests.Suites.Web;

public static class MonitorTests
{
    private const int OrderCount = 400;
    private const int MostPoints = 20;

    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(5);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the monitor counts the same as the report of a run", MonitorCountsRight),
        new("many people who ask the same at once cause one question to the database", PeopleShareAnswers),
        new("a stopped run goes on at the same place, and only with the same script", StoppedRunGoesOn),
        new("the name of a run says its script, its variant and other data sources", NamesAreUnderstood),
    ];

    private static async Task MonitorCountsRight()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var monitor = new SqlRunMonitor(world.OrderDatabase);
        Expect.Equal(0, (await monitor.ListNewest(10, CancellationToken.None)).Count, "runs before the first one");
        var first = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        var second = await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()), startNew: true);
        var runs = await monitor.Describe(await monitor.ListNewest(10, CancellationToken.None), Lease, CancellationToken.None);
        Expect.Equal($"{second.Id}, {first.Id}", string.Join(", ", runs.Select(run => run.Run.Id)), "runs, the newest first");
        var (seen, report) = (runs[1], await world.ReportOn(first));
        Expect.Equal(report.CountsOf(RunPhase.Work), seen.CountsByPhase[RunPhase.Work], "counts of the first pass");
        Expect.Equal(report.CountsOf(RunPhase.SecondPass), seen.CountsByPhase[RunPhase.SecondPass], "counts of the second pass");
        Expect.Equal(0, seen.LiveProcesses, "workers after the run");
        var speed = await monitor.ReadSpeed(first.Id, MostPoints, CancellationToken.None);
        Expect.Equal(report.RecordsRead, speed.Points.Sum(point => point.Records), "records in the speed history");
        Expect.That(speed.Points.Count <= MostPoints * 2, $"at most {MostPoints} points in each pass, but there are {speed.Points.Count}");
        Expect.Equal(null, await monitor.Find(99, CancellationToken.None), "a run that does not exist");
    }

    private static async Task PeopleShareAnswers()
    {
        var answers = new SharedAnswers();
        var asked = 0;
        async Task<string> Ask()
        {
            var number = Interlocked.Increment(ref asked);
            await Task.Delay(100);
            return number == 2 ? throw new InvalidOperationException("the database is away") : $"answer {number}";
        }
        var first = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => answers.Get("runs", Ask, CancellationToken.None)));
        Expect.That(first.All(answer => answer == "answer 1") && asked == 1, $"one question, but there were {asked}");
        await Task.Delay(TimeSpan.FromSeconds(1.2));
        await Expect.Throws<InvalidOperationException>(() => answers.Get("runs", Ask, CancellationToken.None));
        await Task.Delay(TimeSpan.FromSeconds(1.2));
        Expect.Equal("answer 3", await answers.Get("runs", Ask, CancellationToken.None), "answer after the problem is gone");
    }

    private static async Task StoppedRunGoesOn()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        var run = await world.CreateEngine(script).OpenOrJoin(new RunRequest(), CancellationToken.None);
        Expect.That(!await world.Storage.Control.Continue(run.Id, script.Version, CancellationToken.None), "an active run not to be continued");
        await world.Storage.Runs.Stop(run.Id, "Stopped by Dana.", CancellationToken.None);
        Expect.Equal(RunState.Stopped, (await world.CreateEngine(script).WorkOn(run, CancellationToken.None)).State, "state while it is stopped");
        Expect.That(!await world.Storage.Control.Continue(run.Id, "another version", CancellationToken.None), "another script not to continue the run");
        Expect.That(await world.Storage.Control.Continue(run.Id, script.Version, CancellationToken.None), "the same script to continue the run");
        var ended = await world.CreateEngine(script).WorkOn(await world.Storage.Runs.Get(run.Id, CancellationToken.None), CancellationToken.None);
        Expect.Equal(RunState.Passed, ended.State, "state at the end");
        Expect.Equal((long)OrderCount, (await world.ReportOn(run)).CountsOf(RunPhase.Work).Read, "records that were read once");
    }

    private static Task NamesAreUnderstood()
    {
        Expect.Equal("", string.Join(' ', RunningScript.Parse("orders-country").Words), "words of a normal run");
        var run = RunningScript.Parse("orders-country@archive+crm=old-crm+orders=old-orders");
        Expect.Equal("orders-country", run.Script, "script");
        Expect.Equal("--variant archive --use crm=old-crm --use orders=old-orders", string.Join(' ', run.Words), "words of a variant");
        Expect.Equal("--use crm=old-crm", string.Join(' ', RunningScript.Parse("orders-country@crm=old-crm").Words), "words without a variant");
        return Task.CompletedTask;
    }
}
