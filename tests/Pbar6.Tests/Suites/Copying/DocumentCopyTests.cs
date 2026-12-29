using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Scripting;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Flows;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Copying;

public static class DocumentCopyTests
{
    private const int OrderCount = 60;

    private static readonly string[] LostIds = ["30", "200", "410"];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("whole documents are copied from another index, and nothing in them is lost", WholeDocumentsAreCopied),
        new("an upsert of whole documents corrects those that differ and leaves the others alone", DifferentDocumentsAreCorrected),
        new("an update with whole documents adds none, and finds them right the second time", UpdateAddsNone),
        new("a copy through a record that does not name every field is refused, also deep inside", ForgottenFieldIsRefused),
        new("a document that a service adds in the same moment keeps every field", OthersAreNotDamaged),
    ];

    private static async Task WholeDocumentsAreCopied()
    {
        await using var other = await CreateOtherPlace();
        await using var world = await CreateWorldWithLostDocuments();
        var before = await world.ReadDocuments();
        var run = await world.RunToEnd(CreateCopy(world, other, WholeDocuments().InsertMissing().Definition), keepOldValues: true);
        Expect.Equal(RunState.Passed, run.State, "state");
        var (wanted, documents) = (await other.ReadDocuments(), await world.ReadDocuments());
        foreach (var id in LostIds) Expect.That(JsonValues.AreSame(wanted[id], documents[id]), $"document {id} to be {wanted[id].ToJsonString()}, but it is {documents[id].ToJsonString()}");
        foreach (var (id, document) in before) Expect.That(JsonValues.AreSame(document, documents[id]), $"document {id} to stay as it is");
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, mayDelete: true, CancellationToken.None);
        await world.RunToEnd(CreateCopy(world, other, WholeDocuments().InsertMissing().Definition));
        Expect.That(LostIds.All(id => !world.ReadDocuments().Result.ContainsKey(id)), "the copied documents to be gone after an undo");
    }

    private static async Task DifferentDocumentsAreCorrected()
    {
        await using var other = await CreateOtherPlace();
        await using var world = await CreateWorldWithLostDocuments();
        Expect.Equal(RunState.Passed, (await world.RunToEnd(CreateCopy(world, other, WholeDocuments().Upsert().Definition))).State, "state");
        var (wanted, documents) = (await other.ReadDocuments(), await world.ReadDocuments());
        Expect.Equal(wanted.Count, documents.Count, "documents");
        foreach (var (id, document) in wanted) Expect.That(JsonValues.AreSame(document, documents[id]), $"document {id} to be {document.ToJsonString()}, but it is {documents[id].ToJsonString()}");
    }

    private static async Task UpdateAddsNone()
    {
        await using var other = await CreateOtherPlace();
        await using var world = await CreateWorldWithLostDocuments();
        Expect.Equal(RunState.Passed, (await world.RunToEnd(CreateCopy(world, other, WholeDocuments().Definition))).State, "state");
        Expect.That(LostIds.All(id => !world.ReadDocuments().Result.ContainsKey(id)), "the lost documents to stay lost");
        var again = await world.ReportOn(await world.RunToEnd(CreateCopy(world, other, WholeDocuments().Definition), startNew: true));
        Expect.Equal((0L, (long)OrderCount - LostIds.Length), (again.CountsOf(RunPhase.Work).Written, again.CountsOf(RunPhase.Work).AlreadyRight), "written and already right in a second run");
    }

    private static async Task OthersAreNotDamaged()
    {
        foreach (var isUpsert in new[] { false, true })
        {
            await using var other = await CreateOtherPlace();
            await using var world = await CreateWorldWithLostDocuments();
            var source = (await other.ReadDocuments())["30"];
            var added = (JsonObject)source.DeepClone();
            added["note"] = "added by the service";
            added["seller"] = "only here";
            var addsOne = new ActionAtFirst(ExecutionPoint.BeforeWrite, () => world.Index.Put(world.Index.MainIndex, "30", (JsonObject)added.DeepClone()));
            var engine = world.CreateEngine(CreateCopy(world, other, (isUpsert ? WholeDocuments().Upsert() : WholeDocuments().InsertMissing()).Definition), TestWorld.QuickSettings with { ParallelBatches = 1 }, addsOne);
            await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None);
            if (isUpsert) added["note"] = source["note"]?.DeepClone();
            var document = (await world.ReadDocuments())["30"];
            Expect.That(JsonValues.AreSame(added, document), $"document 30 to be {added.ToJsonString()}, but it is {document.ToJsonString()}");
        }
    }

    private static async Task ForgottenFieldIsRefused()
    {
        await using var other = await CreateOtherPlace();
        await using var world = await CreateWorldWithLostDocuments();
        var definition = Reflow.From(Connections.Index<OrderWithAddress>("other-orders")).Update(Connections.Index("orders"), document => document).InsertMissing().Definition;
        var report = await world.ReportOn(await world.RunToEnd(CreateCopy(world, other, definition)));
        Expect.That(report.Run.State != RunState.Passed, "the run not to pass");
        var reason = report.FirstItems.First(item => item.State == AttentionState.Open).Reason;
        Expect.That(reason.Contains("address.street") && reason.Contains(nameof(OrderWithAddress)), $"the field that would be lost, but it says: {reason}");
        Expect.That(LostIds.All(id => !world.ReadDocuments().Result.ContainsKey(id)), "nothing to be added");
    }

    private static Flow<JsonObject> WholeDocuments() => Reflow.From(Connections.Index("other-orders")).Update(Connections.Index("orders"), document => document);

    private static async Task<TestWorld> CreateOtherPlace()
    {
        var other = await TestWorld.Create(OrderCount);
        foreach (var (id, document) in await other.ReadDocuments())
        {
            var whole = (JsonObject)document.DeepClone();
            whole["address"] = new JsonObject { ["city"] = "Haifa", ["street"] = $"Street {id}" };
            whole["parcels"] = new JsonArray(new JsonObject { ["weight"] = 1.50m, ["number"] = 9_007_199_254_740_993 });
            if (id == "200") whole["coupon"] = "WINTER";
            await other.Index.Put(other.Index.MainIndex, id, whole);
        }
        await other.Index.Refresh();
        return other;
    }

    private static async Task<TestWorld> CreateWorldWithLostDocuments()
    {
        var world = await TestWorld.Create(OrderCount);
        foreach (var id in LostIds) await world.Index.Remove(id);
        return world;
    }

    private static ReflowScript CreateCopy<TRow>(TestWorld world, TestWorld other, FlowDefinition<TRow> definition) where TRow : class
    {
        var source = new IndexRecordSource(other.ConnectIndex(), new SortField("orderId", true));
        IRecordTarget[] targets = [new ElasticsearchTarget("orders", world.ConnectIndex(), ElasticsearchValueFormat.Default)];
        return new ReflowScript("copy", "version 1", source, targets, new TypedRecordComputation<TRow>(definition, [], targets, ElasticsearchValueFormat.Default.SerializerOptions), definition.Mode, new HashSet<string>());
    }

    private sealed record Address(string City);

    private sealed record Parcel(decimal Weight, long Number);

    private sealed record OrderWithAddress(long OrderId, long CustomerId, long ProductId, string Kind, double Amount, DateTime CreatedAt, bool Paid, string? Note, Address Address, Parcel[] Parcels);
}
