using Microsoft.Extensions.Logging.Abstractions;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Storage;
using Pbar6.Hermetic.Storage.InProcess;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Assembling;
using Pbar6.Sql.Tables;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;

namespace Pbar6.Tests.Suites.Checks;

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
        .. new[] { false, true }.SelectMany(CreateTests),
        new("a fresh difference waits for the allowed delay, when differences are saved", FreshDifferenceWaits),
        new("a change that was only late raises no alarm, and one that stays does", LateChangeIsForgiven),
        new("a check saves no differences unless the script asks for it", NothingIsSaved),
    ];

    private static IEnumerable<TestCase> CreateTests(bool saves)
    {
        var mode = saves ? ", with saved differences" : "";
        return
        [
            new($"two sources with the same data in other formats are hermetic{mode}", () => SameDataIsHermetic(saves)),
            .. Faults.Select(fault => new TestCase($"the always-on check finds and names {fault.Key}{mode}", () => FaultIsNamed(saves, fault.Value.Damage, fault.Value.Field, fault.Value.Pattern))),
            new($"the always-on check finds records missing on either side{mode}", () => MissingRecordsAreFound(saves)),
            new($"the always-on check notices a time that became milliseconds inside one source{mode}", () => NewFormatIsNoticed(saves)),
            new($"an approved rule closes its group{mode}", () => ApprovedRuleClosesGroup(saves)),
        ];
    }

    private static async Task SameDataIsHermetic(bool saves)
    {
        await using var world = await TestWorld.Create(OrderCount);
        Expect.That((await Inspect(world, saves)).IsHermetic, "no differences");
    }

    private static async Task FaultIsNamed(bool saves, Action<JsonObject> damage, string field, string pattern)
    {
        await using var world = await TestWorld.Create(OrderCount);
        foreach (var id in (string[])["70", "420", "900"])
        {
            var document = OrderDocuments.ToOldDocument(world.OriginalOrders[id]);
            damage(document);
            await world.Index.Put(world.Index.MainIndex, id, document);
        }
        var group = (await Inspect(world, saves)).OpenGroups.Single();
        Expect.Equal((field, pattern, 3L), (group.Field, group.Pattern, group.Records), "group");
    }

    private static async Task MissingRecordsAreFound(bool saves)
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        await world.Tables.Delete(420, CancellationToken.None);
        var patterns = (await Inspect(world, saves)).OpenGroups.Select(group => (group.Pattern, group.ExampleId)).ToHashSet();
        Expect.That(patterns.SetEquals([(PatternDetector.MissingOnRight, "70"), (PatternDetector.MissingOnLeft, "420")]), $"one record missing on each side, but there is {string.Join(", ", patterns)}");
    }

    private static async Task NewFormatIsNoticed(bool saves)
    {
        await using var world = await TestWorld.Create(OrderCount);
        await Inspect(world, saves);
        var document = OrderDocuments.ToOldDocument(world.OriginalOrders["70"]);
        document["createdAt"] = DateTimeOffset.Parse(document["createdAt"]!.GetValue<string>()).ToUnixTimeMilliseconds();
        await world.Index.Put(world.Index.MainIndex, "70", document);
        var groups = (await Inspect(world, saves)).OpenGroups;
        Expect.That(groups.Any(group => group is { Step: "index", Field: "createdAt", Pattern: "new format: whole number" }), $"the time in milliseconds to be noticed, but there is {string.Join("; ", groups)}");
    }

    private static async Task FreshDifferenceWaits()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        Expect.That((await Inspect(world, true, TimeSpan.FromMinutes(15))).IsHermetic, "a fresh difference not to raise an alarm yet");
    }

    private static async Task LateChangeIsForgiven()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        await world.Index.Remove("420");
        var delay = TimeSpan.FromSeconds(3);
        var checking = Inspect(world, false, delay);
        await Task.Delay(delay / 2);
        await world.Index.Put(world.Index.MainIndex, "70", OrderDocuments.ToOldDocument(world.OriginalOrders["70"]));
        var group = (await checking).OpenGroups.Single();
        Expect.Equal((1L, "420"), (group.Records, group.ExampleId), "only the record that stays missing");
    }

    private static async Task NothingIsSaved()
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        foreach (var (saves, expected) in new[] { (false, 0L), (true, 1L) })
        {
            Expect.That(!(await Inspect(world, saves)).IsHermetic, "the missing record to be found");
            Expect.Equal(expected, await world.OrderDatabase.Query(session => session.ReadNumber("select count(*) from PBAR6_MEMORY where KIND like 'difference%'"), CancellationToken.None), $"saved rows when saving is {saves}");
        }
    }

    private static async Task ApprovedRuleClosesGroup(bool saves)
    {
        await using var world = await TestWorld.Create(OrderCount);
        await world.Index.Remove("70");
        var group = (await Inspect(world, saves)).OpenGroups.Single();
        var rules = new SqlDifferenceRules(world.OrderDatabase);
        await rules.Propose("orders", group.Id, DifferenceRule.HarmlessVerdict, "a test order", CancellationToken.None);
        Expect.That(!(await Inspect(world, saves)).IsHermetic, "a proposal alone not to close the group");
        await rules.Approve("orders", group.Id, "Dana", CancellationToken.None);
        Expect.That((await Inspect(world, saves)).IsHermetic, "the approved rule to close the group");
    }

    internal static async Task<CheckSummary> Inspect(TestWorld world, bool saves, TimeSpan? allowedDelay = null)
    {
        var rowFormat = new SqlValueFormat(world.OrderDatabase.Dialect).SerializerOptions;
        var table = new SqlRecordSource(world.OrderDatabase, TableMappingFactory.Create(typeof(Order), "ORDERS", null));
        var index = new ElasticsearchRecordSource(world.Search, world.ConnectIndex().Family, world.Index.ReadAlias, world.ConnectIndex().Schemas, new SortField("orderId", true));
        await world.Index.Refresh();
        var chain = new Chain("orders",
        [
            new ChainLink("table", table, record => ToCommon(record.Fields.Deserialize<Order>(rowFormat)!)),
            new ChainLink("index", index, record => new JsonObject { ["amount"] = record.Fields["amount"]?.DeepClone(), ["createdAt"] = record.Fields["createdAt"]?.DeepClone(), ["kind"] = record.Fields["kind"]?.DeepClone() }),
        ], allowedDelay ?? TimeSpan.FromMilliseconds(-1_000)) { SavesDifferences = saves };
        await new HermeticSchema(world.OrderDatabase).EnsureReady(CancellationToken.None);
        return await new ChainInspector(chain, saves ? new SqlDifferenceLog(world.OrderDatabase) : new LatestDifferences(new SqlDifferenceRules(world.OrderDatabase)), new SqlFormatMemory(world.OrderDatabase), new SecondLook(chain, NullLogger<SecondLook>.Instance)).Inspect(CancellationToken.None);
    }

    private static JsonObject ToCommon(Order order) => new() { ["amount"] = order.Amount, ["createdAt"] = order.CreatedAt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"), ["kind"] = order.Kind };
}
