using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.Suites.Schemas;

public static class SchemaChangeTests
{
    private const int OrderCount = 60;

    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> OnlyOldSchema = new Dictionary<string, IReadOnlyDictionary<string, string>> { [NewSchema.OldVersion] = new Dictionary<string, string>() };
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> NothingRenamed = new Dictionary<string, IReadOnlyDictionary<string, string>>(OnlyOldSchema) { [NewSchema.Version] = new Dictionary<string, string>() };

    private static readonly ExecutionSettings ShortLease = TestWorld.QuickSettings with { Lease = TimeSpan.FromSeconds(1) };

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a table column that is gone or has another type is found", ChangedColumnIsFound),
        new("a script that fits has no concerns", FittingScriptIsRight),
        new("an index with a schema version that the settings don't know is found", UnknownVersionIsFound),
        new("a field that a new schema renamed is found when the settings don't say it", ForgottenRenameIsFound),
        new("old indices without a new field are named, and those that are read-only", OldIndicesAreNamed),
        new("a new field is filled in old indices too, and a read-only one is not passed over", NewFieldReachesOldIndices),
        new("a run does not start when a script does not fit to the data", UnfittingRunDoesNotStart),
        new("a run stops before it writes to an unknown schema, and goes on when the settings know it", RunStopsBeforeUnknownSchema),
    ];

    private static async Task ChangedColumnIsFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var inspector = new TableFieldInspector(world.OrderDatabase, "ORDERS");
        var concerns = await inspector.InspectFields(FieldUsage.Reads, [new UsedField("ORDER_ID", typeof(long), false), new UsedField("SHOP", typeof(string), true)], CancellationToken.None);
        Expect.Equal("SHOP CertainlyWrong", Describe(concerns), "concerns about columns");
        Expect.Equal("every column CertainlyWrong", Describe(await new TableFieldInspector(world.OrderDatabase, "OLD_ORDERS").InspectFields(FieldUsage.Reads, [], CancellationToken.None)), "concerns about a table that is gone");
        if (!TestWorld.UsesRealDatabases) return;
        Expect.Equal("CREATED_AT CertainlyWrong", Describe(await inspector.InspectFields(FieldUsage.Reads, [new UsedField("CREATED_AT", typeof(long), false)], CancellationToken.None)), "concerns about another type");
    }

    private static async Task FittingScriptIsRight()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.CreateIndex(world.Index.NextIndex);
        await world.Index.Put(world.Index.NextIndex, "1", NewSchema.Convert(OrderDocuments.ToOldDocument(world.OriginalOrders["70"] with { OrderId = 1 })));
        Expect.Equal("", Describe(await Inspect(world, NewSchema.Schemas, "kind", "orderId")), "concerns");
    }

    private static async Task UnknownVersionIsFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.CreateIndexWithoutAlias(world.Index.NextIndex);
        Expect.Equal("every field CertainlyWrong", Describe(await Inspect(world, OnlyOldSchema, "kind")), "concerns");
    }

    private static async Task ForgottenRenameIsFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.CreateIndexWithoutAlias(world.Index.NextIndex);
        await world.Index.Put(world.Index.NextIndex, "70", NewSchema.Convert(OrderDocuments.ToOldDocument(world.OriginalOrders["70"])));
        Expect.Equal("kind ProbablyWrong", Describe(await Inspect(world, NothingRenamed, "kind", "orderId")), "concerns");
    }

    private static async Task OldIndicesAreNamed()
    {
        await using var world = await CreateWorldWithOldIndex();
        var document = OrderDocuments.ToOldDocument(world.OriginalOrders["70"]);
        document["weightInKilos"] = 0.5;
        await world.Index.Put(world.Index.MainIndex, "70", document);
        await world.Index.AllowWriting(world.Index.OlderIndex, false);
        var target = new ElasticsearchTarget("search", Connect(world, NothingRenamed), ElasticsearchValueFormat.Default);
        UsedField[] newField = [new UsedField("weightInKilos", typeof(double), true)];
        var concerns = await target.InspectFields(FieldUsage.Writes, newField, CancellationToken.None);
        Expect.Equal("every field WorthALook, weightInKilos WorthALook", Describe(concerns), "concerns");
        Expect.That(concerns[0].Explanation.Contains($"1 of 2 indices are read-only, such as {world.Index.OlderIndex}"), $"the read-only index, but it says: {concerns[0].Explanation}");
        Expect.That(concerns[1].Explanation.Contains($"1 of 2 indices do not have it yet, such as {world.Index.OlderIndex}. Add it to their mapping first, as {(TestWorld.UsesRealDatabases ? "float" : "double")} like in {world.Index.MainIndex}"), $"the index without the field and its type, but it says: {concerns[1].Explanation}");
        await world.Index.RefuseNewFields(world.Index.OlderIndex);
        var strict = (await target.InspectFields(FieldUsage.Writes, newField, CancellationToken.None))[1];
        Expect.That(strict.Explanation.Contains($"Otherwise 1 of them will refuse it, such as {world.Index.OlderIndex}"), $"the index that refuses new fields, but it says: {strict.Explanation}");
    }

    private static async Task NewFieldReachesOldIndices()
    {
        await using var world = await CreateWorldWithOldIndex();
        var script = world.CreateScript(TestWorld.FillCountry(), index: Connect(world, NothingRenamed));
        await world.Index.AllowWriting(world.Index.OlderIndex, false);
        var report = await world.ReportOn(await world.RunToEnd(script));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state with a read-only index");
        Expect.That(report.FirstItems.All(item => item.Reason.Contains("cluster_block_exception") && item.Reason.Contains(world.Index.OlderIndex)), $"the reason, but it says: {report.FirstItems[0].Reason}");
        Expect.That((await world.Index.ReadAll(world.Index.OlderIndex)).Values.All(document => !document.ContainsKey("country")), "nothing to be written into the read-only index");
        await world.Index.AllowWriting(world.Index.OlderIndex, true);
        Expect.Equal(RunState.Passed, (await world.RunToEnd(script, startNew: true)).State, "state after the index was opened");
        foreach (var index in new[] { world.Index.OlderIndex, world.Index.MainIndex })
            Expect.That((await world.Index.ReadAll(index)).Values.All(document => document["country"] is not null), $"the new field in every document of {index}");
    }

    private static async Task UnfittingRunDoesNotStart()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var script = world.CreateScript(TestWorld.FillCountry());
        var gone = new DataUse("OLD_ORDERS", FieldUsage.Reads, [], new TableFieldInspector(world.OrderDatabase, "OLD_ORDERS"));
        var engine = world.CreateEngine(new AssembledScript(script, new UsedData([gone])));
        var problem = await Expect.Throws<UserDecisionNeededException>(() => engine.OpenOrJoin(new RunRequest(), CancellationToken.None));
        Expect.That(problem.Message.Contains("OLD_ORDERS"), $"the table in the message, but it is: {problem.Message}");
        Expect.That(await world.Storage.Runs.FindNewest(script.Name, CancellationToken.None) is null, "no run");
    }

    private static async Task RunStopsBeforeUnknownSchema()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var job = new ActionAtFirst(ExecutionPoint.AfterWrite, () => new ReindexJob(world.Index).Run(world.Index.MainIndex, world.Index.NextIndex, () => Task.CompletedTask));
        var unaware = world.CreateEngine(world.CreateScript(TestWorld.FillCountry(), index: Connect(world, OnlyOldSchema)), ShortLease, job);
        var run = await unaware.OpenOrJoin(new RunRequest(), CancellationToken.None);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => unaware.WorkOn(run, CancellationToken.None));
        Expect.That(problem.Message.Contains(NewSchema.Version), $"the version in the message, but it is: {problem.Message}");
        Expect.That((await world.Index.ReadAll(world.Index.NextIndex)).Values.All(document => !document.ContainsKey("country")), "no document of the new schema to be touched");

        var aware = world.CreateEngine(world.CreateScript(TestWorld.FillCountry(), index: Connect(world, NewSchema.Schemas)), ShortLease);
        Expect.Equal(RunState.Passed, (await aware.WorkOn(await aware.OpenOrJoin(new RunRequest(), CancellationToken.None), CancellationToken.None)).State, "state after the settings know the schema");
        var documents = await world.Index.ReadAll(world.Index.NextIndex);
        Expect.That(documents.All(document => document.Value["geo"]?["country"]?.GetValue<string>() == MadeUpData.CountryOf(world.OriginalOrders[document.Key].CustomerId)), "every country under its new name");
    }

    private static async Task<TestWorld> CreateWorldWithOldIndex()
    {
        var world = await TestWorld.Create(OrderCount);
        var old = world.OriginalOrders.Values.Where(order => order.OrderId % 30 == 0).ToList();
        await world.Index.CreateIndex(world.Index.OlderIndex);
        await world.Index.Fill(world.Index.OlderIndex, old);
        foreach (var order in old) await world.Index.Remove(order.OrderId.ToString());
        return world;
    }

    private static Task<IReadOnlyList<FieldConcern>> Inspect(TestWorld world, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> schemas, params string[] fields) =>
        new ElasticsearchTarget("search", Connect(world, schemas), ElasticsearchValueFormat.Default).InspectFields(FieldUsage.Writes, fields.Select(field => new UsedField(field, field == "orderId" ? typeof(long) : typeof(string), false)).ToList(), CancellationToken.None);

    private static ElasticsearchIndex Connect(TestWorld world, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> schemas) => world.ConnectIndex(writesToNextIndex: true, schemas: schemas);

    private static string Describe(IEnumerable<FieldConcern> concerns) => string.Join(", ", concerns.Select(concern => $"{concern.Field} {concern.Concern}"));
}
