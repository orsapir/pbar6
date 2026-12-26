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

    private static Task<IReadOnlyList<FieldConcern>> Inspect(TestWorld world, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> schemas, params string[] fields) =>
        new ElasticsearchTarget("search", Connect(world, schemas), ElasticsearchValueFormat.Default).InspectFields(FieldUsage.Writes, fields.Select(field => new UsedField(field, field == "orderId" ? typeof(long) : typeof(string), false)).ToList(), CancellationToken.None);

    private static ElasticsearchIndex Connect(TestWorld world, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> schemas) => world.ConnectIndex(writesToNextIndex: true, schemas: schemas);

    private static string Describe(IEnumerable<FieldConcern> concerns) => string.Join(", ", concerns.Select(concern => $"{concern.Field} {concern.Concern}"));
}
