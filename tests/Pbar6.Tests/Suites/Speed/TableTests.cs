using System.Diagnostics;
using Pbar6.Core.Execution;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Sql.Storage.Rows;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Schedules;
using Pbar6.Web.Schedules.Storage;

namespace Pbar6.Tests.Suites.Speed;

public static class TableTests
{
    private const int OrderCount = 600;
    private const int Claims = 60;
    private const double MostTimesSlower = 3;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("pbar6 needs only two tables for runs, checks and schedules", TwoTablesAreEnough),
        new("a new run never meets the tasks of an older pbar", OldTasksAreLeftAlone),
        new("taking a task stays as fast with hundreds of thousands of finished tasks", TakingStaysFast),
    ];

    private static async Task TwoTablesAreEnough()
    {
        await using var world = await TestWorld.Create(20);
        await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        await new HermeticSchema(world.OrderDatabase).EnsureReady(CancellationToken.None);
        await new ScheduleStore(world.OrderDatabase).Add("orders", null, new Rhythm(5, null, null, null), null, "Dana", CancellationToken.None);
        var tables = await world.OrderDatabase.Query(session => session.Read(session.Dialect.SelectTableNames, row => row.Text(0)), CancellationToken.None);
        Expect.Equal("PBAR6_MEMORY, PBAR6_TASKS", string.Join(", ", tables.Where(table => table.StartsWith("PBAR6", StringComparison.OrdinalIgnoreCase)).Order()), "tables of pbar6");
    }

    private static async Task OldTasksAreLeftAlone()
    {
        await using var world = await TestWorld.Create(20);
        await world.ExecuteSql($"insert into {TaskTable.Name} (RUN_ID, IS_DONE, TASK_NO, PHASE, WRITTEN_COUNT) values (7, 1, 1, 1, 500)");
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
        Expect.Equal((8L, RunState.Passed, 20L), (report.Run.Id, report.Run.State, report.CountsOf(RunPhase.Work).Written), "number, state and written records of the new run");
    }

    private static async Task TakingStaysFast()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), TestWorld.QuickSettings with { RecordsPerChunk = 2 });
        var run = await engine.OpenOrJoin(new RunRequest(), CancellationToken.None);
        await Measure(world.Storage.Chunks, run);
        var before = await Measure(world.Storage.Chunks, run);
        await world.ExecuteSql($"insert into {TaskTable.Name} (RUN_ID, IS_DONE, TASK_NO, PHASE, FINISHED_AT) select {run.Id}, 1, 1000000 + row_number() over (order by first_order.ORDER_ID, second_order.ORDER_ID), {(int)RunPhase.Work}, 1 from ORDERS first_order cross join ORDERS second_order");
        var after = await Measure(world.Storage.Chunks, run);
        Expect.That(after < before * MostTimesSlower, $"a claim to stay fast, but it took {before:N2} ms before and {after:N2} ms with {OrderCount * OrderCount:N0} finished tasks");
    }

    private static async Task<double> Measure(IChunkQueue queue, RunInfo run)
    {
        var times = new List<double>();
        for (var claim = 0; claim < Claims; claim++)
        {
            var watch = Stopwatch.StartNew();
            var chunk = (await queue.Claim(run, "worker", 1, TimeSpan.FromMinutes(1), CancellationToken.None)).Single();
            times.Add(watch.Elapsed.TotalMilliseconds);
            await queue.Complete(chunk, "worker", CancellationToken.None);
        }
        return times.Order().ElementAt(Claims / 2);
    }
}
