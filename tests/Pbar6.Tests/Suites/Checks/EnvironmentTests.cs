using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Hermetic;
using Pbar6.Hermetic.Building;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Storage.InProcess;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.References;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Checks;

public static class EnvironmentTests
{
    private const int OrderCount = 80;

    private static readonly TimeSpan NoDelay = TimeSpan.FromMilliseconds(-1_000);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("whole documents of two environments are compared, also fields that only one side has", EveryFieldIsCompared),
        new("fields to ignore raise no alarm, also inside of another field", IgnoredFieldsAreSilent),
        new("a comparison of some dates leaves all others alone, in an index and in a table", OnlyTheseDatesAreCompared),
        new("a record whose date moved out of the compared dates is not lost", MovedRecordIsFound),
        new("a source without a date can't be limited to dates", SourceWithoutDateIsRefused),
        new("a comparison counts its records, and one without any is no success", EmptyComparisonIsNoSuccess),
    ];

    private static async Task EveryFieldIsCompared()
    {
        await using var production = await TestWorld.Create(OrderCount);
        await using var load = await TestWorld.Create(OrderCount);
        Expect.That((await Compare(load, WholeDocuments(production, load))).IsHermetic, "the same data to be hermetic");
        await ChangeDocument(load, "70", document => document["address"] = new JsonObject { ["city"] = "Haifa" });
        await ChangeDocument(load, "200", document => document["amount"] = document["amount"]!.GetValue<double>() * 100);
        await ChangeDocument(load, "210", document => document.Remove("note"));
        await ChangeDocument(production, "210", document => document["note"] = "ring twice");
        var groups = (await Compare(load, WholeDocuments(production, load))).OpenGroups.Select(group => (group.Field, group.Pattern, group.ExampleId)).ToHashSet();
        Expect.That(groups.SetEquals([("address.city", "left is empty", "70"), ("amount", "right = left x 100", "200"), ("note", "right is empty", "210")]), $"three differences, but there is {string.Join(", ", groups)}");
    }

    private static async Task IgnoredFieldsAreSilent()
    {
        await using var production = await TestWorld.Create(OrderCount);
        await using var load = await TestWorld.Create(OrderCount);
        await ChangeDocument(load, "70", document => document["source"] = new JsonObject { ["topic"] = "load.orders", ["offset"] = 7 });
        await ChangeDocument(load, "200", document => document["sourceKind"] = "other");
        var group = (await Compare(load, WholeDocuments(production, load).Ignore("source"))).OpenGroups.Single();
        Expect.Equal("sourceKind", group.Field, "only the field that is not ignored");
    }

    private static async Task OnlyTheseDatesAreCompared()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var inside = world.OriginalOrders["400"];
        var window = new TimeWindow(inside.CreatedAt, inside.CreatedAt.AddMilliseconds(1));
        foreach (var id in new[] { "70", "400" }) await world.Index.Remove(id);
        foreach (var dates in new[] { TimeWindow.Everything, window })
        {
            var found = (await Compare(world, TableAndIndex(world), dates)).OpenGroups.Single();
            Expect.Equal(dates.IsEverything ? 2L : 1L, found.Records, $"missing records in {dates}");
            if (!dates.IsEverything) Expect.Equal("400", found.ExampleId, "the record of these dates");
        }
    }

    private static async Task MovedRecordIsFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var order = world.OriginalOrders["400"];
        await ChangeDocument(world, "400", document => document["createdAt"] = "2020-01-01T00:00:00.000Z");
        var group = (await Compare(world, TableAndIndex(world), new TimeWindow(order.CreatedAt, order.CreatedAt.AddMilliseconds(1)))).OpenGroups.Single();
        Expect.Equal(("createdAt", "other time"), (group.Field, group.Pattern), "a record that is there with another date");
    }

    private static async Task SourceWithoutDateIsRefused()
    {
        await using var world = await TestWorld.Create(OrderCount);
        var window = new TimeWindow(DateTimeOffset.UnixEpoch, null);
        var forgotten = Hermeticity.Chain<OrderFacts>("orders").From(Table(world), ToFacts).Then(Table(world), ToFacts);
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.Run(() => Connect(forgotten).During(window)));
        Expect.That(problem.Message.Contains("ORDERS") && problem.Message.Contains("date"), $"which date is missing, but it says: {problem.Message}");
    }

    private static async Task EmptyComparisonIsNoSuccess()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        var found = await Compare(world, TableAndIndex(world));
        Expect.Equal($"table {OrderCount}, index {OrderCount - 1}", string.Join(", ", found.Listed.Select(source => $"{source.Source} {source.Count}")), "records of each source");
        var longAgo = new TimeWindow(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch.AddDays(1));
        var nothing = await Compare(world, TableAndIndex(world), longAgo);
        Expect.That(nothing is { ComparedNothing: true, IsHermetic: false, OpenGroups.Count: 0 }, "no success without records");
    }

    private static ChainBuilder<JsonObject> WholeDocuments(TestWorld production, TestWorld load) => Hermeticity.Chain<JsonObject>("orders").From(Documents(production, "production"), document => document).Then(Documents(load, "load"), document => document);

    private static ChainBuilder<OrderFacts> TableAndIndex(TestWorld world) => Hermeticity.Chain<OrderFacts>("orders")
        .From(Table(world), ToFacts, date: order => order.CreatedAt)
        .Then(new Reader<Order>("index", Index(world), ElasticsearchValueFormat.Default.SerializerOptions), ToFacts, date: order => order.CreatedAt);

    private static OrderFacts ToFacts(Order order) => new(order.Amount, order.Kind, order.CreatedAt);

    private static Reader<JsonObject> Documents(TestWorld world, string name) => new(name, Index(world), ElasticsearchValueFormat.Default.SerializerOptions);

    private static Reader<Order> Table(TestWorld world) => new("table", new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)), new SqlValueFormat(world.OrderDatabase.Dialect).SerializerOptions);

    private static ElasticsearchRecordSource Index(TestWorld world)
    {
        var index = world.ConnectIndex();
        return new ElasticsearchRecordSource(world.Search, index.Family, world.Index.ReadAlias, index.Schemas, new SortField("orderId", true));
    }

    private static async Task ChangeDocument(TestWorld world, string id, Action<JsonObject> change)
    {
        var document = (JsonObject)(await world.ReadDocuments())[id].DeepClone();
        change(document);
        await world.Index.Put(world.Index.MainIndex, id, document);
        await world.Index.Refresh();
    }

    private static Chain Connect<TCommon>(ChainBuilder<TCommon> check) where TCommon : class => check.AllowDelay(NoDelay).Definition.Connect(null!);

    private static async Task<CheckSummary> Compare<TCommon>(TestWorld world, ChainBuilder<TCommon> check, TimeWindow? dates = null) where TCommon : class
    {
        await world.Index.Refresh();
        await new HermeticSchema(world.OrderDatabase).EnsureReady(CancellationToken.None);
        var chain = Connect(check).During(dates ?? TimeWindow.Everything);
        return await new ChainInspector(chain, new LatestDifferences(new SqlDifferenceRules(world.OrderDatabase)), new SqlFormatMemory(world.OrderDatabase), new SecondLook(chain, NullLogger<SecondLook>.Instance)).Inspect(CancellationToken.None);
    }

    private sealed record OrderFacts(double Amount, string Kind, DateTime CreatedAt);

    private sealed record Reader<TRow>(string Name, IRecordSource Source, JsonSerializerOptions Format) : IReaderReference<TRow> where TRow : class
    {
        public ConnectedReader ConnectReader(PlatformConnections connections) => new(Name, Source, Format);
    }
}
