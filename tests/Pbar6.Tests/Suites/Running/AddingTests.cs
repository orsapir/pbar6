using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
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
        new("an added record is removed when its source is deleted during the run", AdditionWithoutSourceIsRemoved),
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

    private static async Task AdditionWithoutSourceIsRemoved()
    {
        await using var world = await CreateWorldWithMissingDocuments();
        var deletesSource = new ActionAtFirst(ExecutionPoint.AfterWrite, () => world.Tables.Delete(30, CancellationToken.None));
        var engine = world.CreateEngine(world.CreateScript(Adding(WriteMode.Upsert)), TestWorld.QuickSettings with { ParallelBatches = 1 }, deletesSource);
        var run = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
        Expect.Equal(RunState.Passed, run.State, "state");
        Expect.That(!(await world.ReadDocuments()).ContainsKey("30"), "the document without a source to be removed again");
        Expect.That((await world.ReadDocuments()).ContainsKey("200"), "the other added documents to stay");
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
