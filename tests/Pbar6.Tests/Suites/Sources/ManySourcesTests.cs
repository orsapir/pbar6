using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Files;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Apis;
using Pbar6.Scripting.Assembling;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Helpers;

namespace Pbar6.Tests.Suites.Sources;

public static class ManySourcesTests
{
    private const int OrderCount = 80;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("four data sources in a row are hermetic: table, index, file and API", FourSourcesAreHermetic),
        new("a difference in a chain of four names the step where it starts", DifferenceNamesItsStep),
        new("two sources that can't list their records are refused", TwoApisAreRefused),
        new("records from a file are read in the order of their IDs", FileIsReadInOrder),
    ];

    private static async Task FourSourcesAreHermetic()
    {
        await using var world = await TestWorld.Create(OrderCount);
        using var folder = new TemporaryFolder();
        Expect.That((await Inspect(world, folder, _ => { })).IsHermetic, "no differences between the four");
    }

    private static async Task DifferenceNamesItsStep()
    {
        await using var world = await TestWorld.Create(OrderCount);
        using var folder = new TemporaryFolder();
        var summary = await Inspect(world, folder, order => { if (order["orderId"]!.GetValue<long>() == 70) order["kind"] = "lost on the way"; });
        Expect.That(summary.OpenGroups.Select(group => group.Step).ToHashSet().SetEquals(["index -> file", "file -> api"]), $"the steps around the file, but there is {string.Join(", ", summary.OpenGroups.Select(group => group.Step))}");
    }

    private static Task TwoApisAreRefused()
    {
        ChainLink CreateApi(string name) => new(name, new ApiRecordReader(new ApiClient(name, new HttpClient(), 1, null), "/orders/{id}"), record => record.Fields);
        return Expect.Throws<UserDecisionNeededException>(() => Task.Run(() => new Chain("orders", [CreateApi("a"), CreateApi("b")], TimeSpan.Zero)));
    }

    private static async Task FileIsReadInOrder()
    {
        using var folder = new TemporaryFolder();
        folder.Write("orders.jsonl", ["""{"orderId":100}""", """{"orderId":9}""", "", """{"orderId":20}"""]);
        IRecordSource source = new FileRecordSource(new FileFolder(folder.Path), "orders.jsonl", "orderId");
        var plan = await source.PlanRanges(KeyRange.Everything, 2, CancellationToken.None);
        plan.EnsureCovers(KeyRange.Everything);
        Expect.Equal((3L, 2), (plan.RecordCount, plan.Ranges.Count), "records and ranges");
        var first = await source.ReadNext(plan.Ranges[0], new BatchLimit(10, long.MaxValue), CancellationToken.None);
        var second = await source.ReadNext(plan.Ranges[1], new BatchLimit(10, long.MaxValue), CancellationToken.None);
        Expect.Equal("9,20|100", $"{string.Join(',', first.Select(record => record.Id))}|{string.Join(',', second.Select(record => record.Id))}", "IDs in both ranges");
    }

    private static async Task<CheckSummary> Inspect(TestWorld world, TemporaryFolder folder, Action<JsonObject> damageFile)
    {
        var documents = await world.ReadDocuments();
        folder.Write("orders.jsonl", documents.Values.Select(document =>
        {
            var copy = (JsonObject)document.DeepClone();
            damageFile(copy);
            return copy.ToJsonString();
        }));
        var api = new AnsweringHandler(request => documents[request.RequestUri!.Segments[^1]].ToJsonString());
        var rowFormat = new SqlValueFormat(world.OrderDatabase.Dialect).SerializerOptions;
        var index = world.ConnectIndex();
        var chain = new Chain("orders",
        [
            new ChainLink("table", new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null)), record => Describe(record.Fields.Deserialize<Order>(rowFormat)!)),
            new ChainLink("index", new ElasticsearchRecordSource(world.Search, index.Family, world.Index.ReadAlias, index.Schemas, new SortField("orderId", true)), DescribeDocument),
            new ChainLink("file", new FileRecordSource(new FileFolder(folder.Path), "orders.jsonl", "orderId"), DescribeDocument),
            new ChainLink("api", new ApiRecordReader(new ApiClient("api", new HttpClient(api) { BaseAddress = new Uri("http://api/") }, 10, null), "/orders/{id}"), DescribeDocument),
        ], TimeSpan.FromMilliseconds(-1_000));
        await new HermeticSchema(world.OrderDatabase).EnsureReady(CancellationToken.None);
        return await new ChainInspector(chain, new SqlDifferenceLog(world.OrderDatabase), new SqlFormatMemory(world.OrderDatabase), new SecondLook(chain, NullLogger<SecondLook>.Instance)).Inspect(CancellationToken.None);
    }

    private static JsonObject DescribeDocument(SourceRecord record) => Describe(record.Fields.Deserialize<Order>(ElasticsearchValueFormat.Default.SerializerOptions)!);

    private static JsonObject Describe(Order order) => new() { ["amount"] = order.Amount, ["kind"] = order.Kind, ["paid"] = order.Paid };
}
