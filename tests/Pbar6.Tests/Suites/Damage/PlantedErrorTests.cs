using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;
using Pbar6.Tests.World.Faults;

namespace Pbar6.Tests.Suites.Damage;

public static class PlantedErrorTests
{
    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a value that the database stores differently is found", DifferentStoredValueIsFound),
        new("a chunk marked as finished without work is found", () => InBothModes(FinishedChunkWithoutWorkIsFound)),
        new("a chunk that disappeared is found", () => InBothModes(LostChunkIsFound)),
        new("a value damaged after the write is found", () => InBothModes(DamagedValueIsFound)),
        new("records that got their old values back are repaired and reported", () => InBothModes(RevertedRecordsAreRepaired)),
        new("records whose source changed after they were written are written again", () => InBothModes(ChangedSourceIsWrittenAgain)),
        new("a busy database only slows the run down", BusyDatabaseOnlySlowsDown),
        new("a statement that the driver cancels by itself is tried again, and one that somebody cancelled is not", SuddenCancelIsTriedAgain),
    ];

    private static async Task DifferentStoredValueIsFound()
    {
        await using var world = await TestWorld.Create(60, faults: new StoresOneCountryWrong("250"));
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal("250", report.FirstItems.Single().RecordId, "record");
    }

    private static async Task SuddenCancelIsTriedAgain()
    {
        await using var world = await TestWorld.Create(5);
        var tries = 0;
        var retry = new RetryPolicy(new Backoff(TestWorld.QuickSettings), NullLogger<RetryPolicy>.Instance);
        var orders = await retry.Run(() => world.OrderDatabase.Query(session => ++tries < 3 ? throw new TaskCanceledException() : session.ReadNumber("select count(*) from ORDERS"), CancellationToken.None), CancellationToken.None);
        Expect.Equal((5L, 3), (orders, tries), "orders and tries");
        using var stopped = new CancellationTokenSource();
        await Expect.Throws<OperationCanceledException>(() => retry.Run(() => world.OrderDatabase.Query<long>(_ => { tries++; stopped.Cancel(); throw new TaskCanceledException(); }, stopped.Token), stopped.Token));
        Expect.Equal(4, tries, "tries after somebody cancelled it");
    }

    private static Task FinishedChunkWithoutWorkIsFound(RunRequest request) => SecondPassFindsUnworkedChunk(request, "update PBAR6_TASKS set IS_DONE = 1, FINISHED_AT = 0 where TASK_NO = 2");

    private static Task LostChunkIsFound(RunRequest request) => SecondPassFindsUnworkedChunk(request, "delete from PBAR6_TASKS where TASK_NO = 2");

    private static async Task SecondPassFindsUnworkedChunk(RunRequest request, params string[] sabotage)
    {
        await using var world = await TestWorld.Create(80);
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()));
        var run = await engine.OpenOrJoin(request, CancellationToken.None);
        foreach (var sql in sabotage) await world.ExecuteSql(sql);
        var report = await world.ReportOn(await engine.WorkOn(run, CancellationToken.None));
        await ExpectFoundRecords(world, request, report, TestWorld.QuickSettings.RecordsPerChunk);
    }

    private static async Task DamagedValueIsFound(RunRequest request)
    {
        await using var world = await TestWorld.Create(60);
        var damage = new ActionBeforeSecondPass(world, () => world.ExecuteSql("update ORDERS set COUNTRY = 'XX' where ORDER_ID = 250"));
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: damage);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(request, CancellationToken.None), CancellationToken.None));
        await ExpectFoundRecords(world, request, report, 1);
        if (request.KeepOldValues) Expect.Equal("250", report.FirstItems.Single().RecordId, "record");
    }

    private static async Task RevertedRecordsAreRepaired(RunRequest request)
    {
        await using var world = await TestWorld.Create(60);
        var blindJob = new ActionBeforeSecondPass(world, async () =>
        {
            foreach (var order in world.OriginalOrders.Values) await world.Index.Put(world.Index.MainIndex, order.OrderId.ToString(), OrderDocuments.ToOldDocument(order));
        });
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: blindJob);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(request, CancellationToken.None), CancellationToken.None));
        Expect.Equal((RunState.Passed, 60L), (report.Run.State, report.CountsOf(RunPhase.SecondPass).Written), "state and repaired records");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task ChangedSourceIsWrittenAgain(RunRequest request)
    {
        await using var world = await TestWorld.Create(60);
        var liveChange = new ActionBeforeSecondPass(world, () => world.ExecuteSql("update ORDERS set CUSTOMER_ID = 3 where ORDER_ID = 250"));
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: liveChange);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(request, CancellationToken.None), CancellationToken.None));
        Expect.Equal((RunState.Passed, 1L), (report.Run.State, report.CountsOf(RunPhase.SecondPass).Written), "state and records written again");
        Expect.Equal(MadeUpData.CountryOf(3), (await world.ReadDocuments())["250"]["country"]!.GetValue<string>(), "country of the new customer");
    }

    private static async Task BusyDatabaseOnlySlowsDown()
    {
        await using var world = await TestWorld.Create(100, faults: new OftenBusy());
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()))).State, "state");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task InBothModes(Func<RunRequest, Task> test)
    {
        await test(TestWorld.KeepingOldValues);
        await test(new RunRequest());
    }

    private static async Task ExpectFoundRecords(TestWorld world, RunRequest request, RunReport report, int records)
    {
        if (request.KeepOldValues)
        {
            Expect.Equal((RunState.NeedsDecision, (long)records), (report.Run.State, report.OpenItems), "state and records that a person must look at");
            return;
        }
        Expect.Equal((RunState.Passed, (long)records), (report.Run.State, report.CountsOf(RunPhase.SecondPass).Written), "state and records that the second pass wrote again");
        await Verify.EveryCountryIsFilled(world);
    }
}
