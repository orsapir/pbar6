using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Schemas;

public static class PlaceTests
{
    private const int OrderCount = 240;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("missing documents go back to the index that their time and fields decide", MissingDocumentsGoHome),
        new("missing documents reach the new index when the reindex job switches during the run", MissingDocumentsSurviveReindex),
        new("existing documents are changed in the index where they are", ExistingDocumentsStay),
        new("a document without an index for it is put aside and not written anywhere", DocumentWithoutIndexIsPutAside),
    ];

    private static async Task MissingDocumentsGoHome()
    {
        await using var world = await AgingWorld.Create(OrderCount);
        await world.Lose(order => order.OrderId % 70 == 0);
        Expect.Equal(RunState.Passed, (await world.Inner.RunToEnd(world.CreateScript(WriteMode.InsertMissing))).State, "state");
        await world.ExpectEveryOrderAtHome(NewSchema.OldVersion);
    }

    private static async Task MissingDocumentsSurviveReindex()
    {
        await using var world = await AgingWorld.Create(OrderCount);
        await world.Lose(order => order.OrderId % 30 == 0);
        var script = world.CreateScript(WriteMode.InsertMissing);
        var job = new ActionAtFirst(ExecutionPoint.AfterWrite, () => new ReindexJob(world.Inner.Index).Run(world.LastIndex(NewSchema.OldVersion), world.LastIndex(NewSchema.Version), () => Task.CompletedTask));
        var engine = world.Inner.CreateEngine(script, observer: job);
        var run = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
        Expect.Equal(RunState.Passed, run.State, "state");
        await world.ExpectEveryOrderAtHome(NewSchema.Version);
    }

    private static async Task ExistingDocumentsStay()
    {
        await using var world = await AgingWorld.Create(OrderCount);
        var stranger = world.Orders.Last();
        var wrongHome = world.FindHome(world.Orders.First());
        await world.Inner.Index.RemoveFrom(world.FindHome(stranger), stranger.OrderId.ToString());
        await world.Inner.Index.Put(wrongHome, stranger.OrderId.ToString(), OrderDocuments.ToOldDocument(stranger));
        Expect.Equal(RunState.Passed, (await world.Inner.RunToEnd(world.CreateScript(WriteMode.Upsert, "seen"))).State, "state");
        Expect.Equal("seen", (await world.Inner.Index.ReadAll(wrongHome))[stranger.OrderId.ToString()]["note"]?.GetValue<string>(), "changed field");
        Expect.That(!(await world.Inner.Index.ReadAll(world.FindHome(stranger))).ContainsKey(stranger.OrderId.ToString()), "no second copy");
    }

    private static async Task DocumentWithoutIndexIsPutAside()
    {
        await using var world = await AgingWorld.Create(OrderCount);
        var oldest = world.Orders.First();
        var removed = world.FindHome(oldest);
        await world.Inner.Index.DeleteIndex(removed);
        var run = await world.Inner.RunToEnd(world.CreateScript(WriteMode.InsertMissing), TestWorld.QuickSettings with { OpenPercentBeforeStop = 100 });
        Expect.Equal(RunState.NeedsDecision, run.State, "state");
        var items = (await world.Inner.ReportOn(run)).FirstItems;
        Expect.That(items.Count > 0 && items.All(item => item.Reason.Contains("has no such index")), $"the reason, but it is {items.FirstOrDefault()?.Reason}");
    }
}
