using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Running;

public static class AddingTests
{
    private static readonly string[] MissingIds = ["30", "200", "610"];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("an update does not add missing records", UpdateDoesNotAdd),
        new("an upsert changes existing records and adds missing ones", UpsertAddsMissing),
        new("a record that the run added and a service then changed keeps every field", ChangedAdditionStaysWhole),
        new("insert missing leaves existing records alone", InsertMissingLeavesExisting),
        new("an added record whose source is deleted during the run is shown to a person, and never deleted by itself", LeftoverIsShown),
        new("an added record whose source is deleted during the run is deleted when the person says so", LeftoverIsDeletedWhenAsked),
        new("a record that a new version of the script does not want any more is not deleted by itself", UnwantedAdditionIsShown),
    ];

    private static async Task UpdateDoesNotAdd()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var report = await world.ReportOn(await world.RunToEnd(world.CreateScript(TestWorld.FillCountry())));
        Expect.Equal(MissingIds.Length, report.CountsOf(RunPhase.Work).Missing, "missing records");
        var documents = await world.ReadDocuments();
        Expect.That(MissingIds.All(id => !documents.ContainsKey(id)), "the missing documents to stay missing");
    }

    private static async Task ChangedAdditionStaysWhole()
    {
        foreach (var mode in new[] { WriteMode.Upsert, WriteMode.InsertMissing })
        {
            await using var world = await CreateWorldWithMissingDocuments();
            var changed = Verify.WithCountry(world.OriginalOrders["30"] with { Amount = 1.25 });
            var settings = TestWorld.QuickSettings with { ParallelBatches = 1, Lease = TimeSpan.FromMilliseconds(400) };
            var script = world.CreateScript(Adding(mode));
            var dies = new ActionAtFirst(ExecutionPoint.AfterWrite, async () =>
            {
                await world.Tables.Save(changed, CancellationToken.None);
                await world.Index.Put(world.Index.MainIndex, "30", OrderDocuments.ToDocument(changed));
                throw new ProcessDiedException();
            });
            var first = world.CreateEngine(script, settings, dies);
            var run = await first.OpenOrJoin(new RunRequest(), CancellationToken.None);
            await Expect.Throws<ProcessDiedException>(() => first.WorkOn(run, CancellationToken.None));
            Expect.Equal(RunState.Passed, (await world.CreateEngine(script, settings).WorkOn(run, CancellationToken.None)).State, $"state with {mode}");
            ExpectWholeDocument((await world.ReadDocuments())["30"], changed);
        }
    }

    private static async Task UpsertAddsMissing()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var run = await world.RunToEnd(world.CreateScript(Adding(WriteMode.Upsert)));
        Expect.Equal(RunState.Passed, run.State, "state");
        var documents = await world.ReadDocuments();
        foreach (var id in MissingIds) ExpectWholeDocument(documents[id], Verify.WithCountry(world.OriginalOrders[id]));
        Expect.Equal(MadeUpData.CountryOf(world.OriginalOrders["10"].CustomerId), documents["10"]["country"]?.GetValue<string>(), "country of an existing record");
    }

    private static async Task InsertMissingLeavesExisting()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(Adding(WriteMode.InsertMissing)))).State, "state");
        var documents = await world.ReadDocuments();
        Expect.That(!documents["10"].ContainsKey("country"), "existing documents to stay as they are");
        foreach (var id in MissingIds) ExpectWholeDocument(documents[id], Verify.WithCountry(world.OriginalOrders[id]));
    }

    private static async Task LeftoverIsShown()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var run = await RunWhileSourceIsDeleted(world, new RunRequest());
        await ExpectLeftover(world, run);
        await world.Storage.Control.RetryOpenRecords(run.Id, mayDelete: false, CancellationToken.None);
        await ExpectLeftover(world, await world.RunToEnd(world.CreateScript(Adding(WriteMode.Upsert))));
        await world.Storage.Control.AcceptOpenRecords(run.Id, "Dana", "it may stay", CancellationToken.None);
        Expect.Equal(RunState.Passed, (await world.Storage.Runs.Get(run.Id, CancellationToken.None)).State, "state after a person accepted it");
        Expect.That((await world.ReadDocuments()).ContainsKey("30"), "the document to stay");
    }

    private static async Task LeftoverIsDeletedWhenAsked()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var run = await RunWhileSourceIsDeleted(world, new RunRequest());
        await world.Storage.Control.RetryOpenRecords(run.Id, mayDelete: true, CancellationToken.None);
        Expect.Equal(RunState.Passed, (await world.RunToEnd(world.CreateScript(Adding(WriteMode.Upsert)))).State, "state after a retry that may delete");
        await ExpectOnlyLeftoverIsGone(world);

        await using var other = await CreateWorldWithMissingDocuments();
        Expect.Equal(RunState.Passed, (await RunWhileSourceIsDeleted(other, new RunRequest { MayDelete = true })).State, "state of a run that may delete");
        await ExpectOnlyLeftoverIsGone(other);
    }

    private static async Task UnwantedAdditionIsShown()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var dies = world.CreateEngine(world.CreateScript(Adding(WriteMode.Upsert)), TestWorld.QuickSettings with { ParallelBatches = 1 }, new ActionBeforeSecondPass(world, () => throw new ProcessDiedException()));
        var run = await dies.OpenOrJoin(new RunRequest(), CancellationToken.None);
        await Expect.Throws<ProcessDiedException>(() => dies.WorkOn(run, CancellationToken.None));
        Expect.That((await world.ReadDocuments()).ContainsKey("30"), "the first version to add the document");
        var changed = Adding(WriteMode.Upsert);
        changed.IsWanted = order => order.OrderId != 30;
        await world.Storage.Control.ChangeVersion(run.Id, "version 2", CancellationToken.None);
        await ExpectLeftover(world, await world.RunToEnd(world.CreateScript(changed, "version 2")));
    }

    private static async Task<RunInfo> RunWhileSourceIsDeleted(TestWorld world, RunRequest request)
    {
        var deletesSource = new ActionAtFirst(ExecutionPoint.AfterWrite, () => world.Tables.Delete(30, CancellationToken.None));
        var engine = world.CreateEngine(world.CreateScript(Adding(WriteMode.Upsert)), TestWorld.QuickSettings with { ParallelBatches = 1 }, deletesSource);
        return await engine.WorkOn(await engine.OpenOrJoin(request, CancellationToken.None), CancellationToken.None);
    }

    private static async Task ExpectLeftover(TestWorld world, RunInfo run)
    {
        var report = await world.ReportOn(run);
        Expect.Equal((RunState.NeedsDecision, 1L), (report.Run.State, report.OpenItems), "state and records that need a decision");
        var item = report.FirstItems.Single(item => item.State == AttentionState.Open);
        Expect.That(item.RecordId == "30" && item.Reason.Contains("never deletes by itself") && item.Reason.Contains("retry --may-delete"), $"what a person can do with record 30, but it says: {item}");
        Expect.That((await world.ReadDocuments()).ContainsKey("30"), "the document to be there still");
    }

    private static async Task ExpectOnlyLeftoverIsGone(TestWorld world)
    {
        var documents = await world.ReadDocuments();
        Expect.That(!documents.ContainsKey("30"), "the document without a source to be deleted");
        Expect.That(documents.ContainsKey("200") && documents.ContainsKey("610"), "the other added documents to stay");
    }

    private static async Task<TestWorld> CreateWorldWithMissingDocuments()
    {
        var world = await TestWorld.Create(80);
        foreach (var id in MissingIds) await world.Index.Remove(id);
        return world;
    }

    private static Scripting.Flows.FlowDefinition<Order> Adding(WriteMode mode)
    {
        var definition = TestWorld.FillCountry();
        definition.Mode = mode;
        return definition;
    }

    private static void ExpectWholeDocument(JsonObject document, Order order) =>
        Expect.That(JsonValues.AreSame(OrderDocuments.ToDocument(order), document), $"a whole document for {order.OrderId}, but it is {document.ToJsonString()}");
}
