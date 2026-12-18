using Pbar6.Elasticsearch.Documents;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Assembling;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Sources;

public static class HermeticTests
{
    private const int OrderCount = 120;

    private static readonly IReadOnlyDictionary<string, (Action<JsonObject> Damage, string Field, string Pattern)> Faults = new Dictionary<string, (Action<JsonObject>, string, string)>
    {
        ["an amount 100 times too big"] = (document => document["amount"] = document["amount"]!.GetValue<double>() * 100, "amount", "right = left x 100"),
        ["a time two hours off"] = (document => document["createdAt"] = DateTimeOffset.Parse(document["createdAt"]!.GetValue<string>()).AddHours(2).ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), "createdAt", "right is +2 hours"),
        ["an empty value"] = (document => document["kind"] = null, "kind", "right is empty"),
    };

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("two sources with the same data in other formats are hermetic", SameDataIsHermetic),
        .. Faults.Select(fault => new TestCase($"the always-on check finds and names {fault.Key}", () => FaultIsNamed(fault.Value.Damage, fault.Value.Field, fault.Value.Pattern))),
        new("the always-on check finds records missing on either side", MissingRecordsAreFound),
        new("the always-on check notices a time that became milliseconds inside one source", NewFormatIsNoticed),
        new("a fresh difference waits for the allowed delay", FreshDifferenceWaits),
        new("an approved rule closes its group", ApprovedRuleClosesGroup),
    ];

    private static async Task SameDataIsHermetic()
    {
        await using var world = await TestWorld.Create(OrderCount);
        Expect.That((await Inspect(world)).IsHermetic, "no differences");
    }

    private static async Task FaultIsNamed(Action<JsonObject> damage, string field, string pattern)
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var id in (string[])["70", "420", "900"])
        {
            var document = OrderDocuments.ToOldDocument(world.OriginalOrders[id]);
            damage(document);
            await world.Index.Put(world.Index.MainIndex, id, document);
        }
        var group = (await Inspect(world)).OpenGroups.Single();
        Expect.Equal((field, pattern, 3L), (group.Field, group.Pattern, group.Records), "group");
    }

    private static async Task MissingRecordsAreFound()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        await world.Tables.Delete(420, CancellationToken.None);
        var patterns = (await Inspect(world)).OpenGroups.Select(group => (group.Pattern, group.ExampleId)).ToHashSet();
        Expect.That(patterns.SetEquals([(PatternDetector.MissingOnRight, "70"), (PatternDetector.MissingOnLeft, "420")]), $"one record missing on each side, but there is {string.Join(", ", patterns)}");
    }

    private static async Task NewFormatIsNoticed()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await Inspect(world);
        var document = OrderDocuments.ToOldDocument(world.OriginalOrders["70"]);
        document["createdAt"] = DateTimeOffset.Parse(document["createdAt"]!.GetValue<string>()).ToUnixTimeMilliseconds();
        await world.Index.Put(world.Index.MainIndex, "70", document);
        var groups = (await Inspect(world)).OpenGroups;
        Expect.That(groups.Any(group => group is { Step: "index", Field: "createdAt", Pattern: "new format: whole number" }), $"the time in milliseconds to be noticed, but there is {string.Join("; ", groups)}");
    }

    private static async Task FreshDifferenceWaits()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        Expect.That((await Inspect(world, TimeSpan.FromMinutes(15))).IsHermetic, "a fresh difference not to raise an alarm yet");
    }

    private static async Task ApprovedRuleClosesGroup()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        var group = (await Inspect(world)).OpenGroups.Single();
        var rules = new SqlDifferenceRules(world.OrderDatabase);
        await rules.Propose("orders", group, SqlDifferenceLog.HarmlessVerdict, "a test order", CancellationToken.None);
        Expect.That(!(await Inspect(world)).IsHermetic, "a proposal alone not to close the group");
        await rules.Approve("orders", group, "Dana", CancellationToken.None);
        Expect.That((await Inspect(world)).IsHermetic, "the approved rule to close the group");
    }

    private static async Task<CheckSummary> Inspect(TestWorld world, TimeSpan? allowedDelay = null)
    {
        var rowFormat = new SqlValueFormat(world.OrderDatabase.Dialect).SerializerOptions;
        var table = new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null));
        var index = new ElasticsearchRecordSource(world.Search, world.ConnectIndex().Family, world.Index.ReadAlias, world.ConnectIndex().Schemas, new SortField("orderId", true));
        await world.Index.Refresh();
        var chain = new Chain("orders",
        [
            new ChainLink("table", table, record => ToCommon(record.Fields.Deserialize<Order>(rowFormat)!)),
            new ChainLink("index", index, record => new JsonObject { ["amount"] = record.Fields["amount"]?.DeepClone(), ["createdAt"] = record.Fields["createdAt"]?.DeepClone(), ["kind"] = record.Fields["kind"]?.DeepClone() }),
        ], allowedDelay ?? TimeSpan.FromMilliseconds(-1_000));
        await new HermeticSchema(world.OrderDatabase).EnsureCreated(CancellationToken.None);
        return await new ChainInspector(chain, new SqlDifferenceLog(world.OrderDatabase), new SqlFormatMemory(world.OrderDatabase)).Inspect(CancellationToken.None);
    }

    private static JsonObject ToCommon(Order order) => new() { ["amount"] = order.Amount, ["createdAt"] = order.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), ["kind"] = order.Kind };
}
