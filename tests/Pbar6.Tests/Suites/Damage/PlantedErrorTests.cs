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
        new("a chunk marked as finished without work is found", FinishedChunkWithoutWorkIsFound),
        new("a chunk that disappeared is found", LostChunkIsFound),
        new("a value damaged after the write is found", DamagedValueIsFound),
        new("records that got their old values back are repaired and reported", RevertedRecordsAreRepaired),
        new("records whose source changed after they were written are written again", ChangedSourceIsWrittenAgain),
        new("a busy database only slows the run down", BusyDatabaseOnlySlowsDown),
    ];

    private static async Task DifferentStoredValueIsFound()
    {
        await using var world = await TestWorld.Create(60, faults: new StoresOneCountryWrong("250"));
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal("250", report.FirstItems.Single().RecordId, "record");
    }

    private static Task FinishedChunkWithoutWorkIsFound() => SecondPassFindsUnworkedChunk("""
        insert into PBAR6_FINISHED_CHUNK (RUN_ID, CHUNK_NO, PHASE, AFTER_ID, UP_TO_ID, FINISHED_AT)
        select RUN_ID, CHUNK_NO, PHASE, AFTER_ID, UP_TO_ID, 0 from PBAR6_CHUNK where CHUNK_NO = 2
        """, "delete from PBAR6_CHUNK where CHUNK_NO = 2");

    private static Task LostChunkIsFound() => SecondPassFindsUnworkedChunk("delete from PBAR6_CHUNK where CHUNK_NO = 2");

    private static async Task SecondPassFindsUnworkedChunk(params string[] sabotage)
    {
        await using var world = await TestWorld.Create(80);
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()));
        var run = await engine.OpenOrJoin(new RunRequest(), CancellationToken.None);
        foreach (var sql in sabotage) await world.ExecuteSql(sql);
        var report = await world.ReportOn(await engine.WorkOn(run, CancellationToken.None));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal(TestWorld.QuickSettings.RecordsPerChunk, (int)report.OpenItems, "records found by the second pass");
    }

    private static async Task DamagedValueIsFound()
    {
        await using var world = await TestWorld.Create(60);
        var damage = new ActionBeforeSecondPass(world, () => world.ExecuteSql("update ORDERS set COUNTRY = 'XX' where ORDER_ID = 250"));
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: damage);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal("250", report.FirstItems.Single().RecordId, "record");
    }

    private static async Task RevertedRecordsAreRepaired()
    {
        await using var world = await TestWorld.Create(60);
        var blindJob = new ActionBeforeSecondPass(world, async () =>
        {
            foreach (var order in world.OriginalOrders.Values) await world.Index.Put(world.Index.MainIndex, order.OrderId.ToString(), OrderDocuments.ToOldDocument(order));
        });
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: blindJob);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None));
        Expect.Equal((RunState.Passed, 60L), (report.Run.State, report.CountsOf(RunPhase.SecondPass).Written), "state and repaired records");
        await Verify.EveryCountryIsFilled(world);
    }

    private static async Task ChangedSourceIsWrittenAgain()
    {
        await using var world = await TestWorld.Create(60);
        var liveChange = new ActionBeforeSecondPass(world, () => world.ExecuteSql("update ORDERS set CUSTOMER_ID = 3 where ORDER_ID = 250"));
        var engine = world.CreateEngine(world.CreateScript(TestWorld.FillCountry()), observer: liveChange);
        var report = await world.ReportOn(await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None));
        Expect.Equal((RunState.Passed, 1L), (report.Run.State, report.CountsOf(RunPhase.SecondPass).Written), "state and records written again");
        Expect.Equal(MadeUpData.CountryOf(3), (await world.ReadDocuments())["250"]["country"]!.GetValue<string>(), "country of the new customer");
    }

    private static async Task BusyDatabaseOnlySlowsDown()
    {
        await using var world = await TestWorld.Create(100, faults: new OftenBusy());
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()))).State, "state");
        await Verify.EveryCountryIsFilled(world);
    }
}
