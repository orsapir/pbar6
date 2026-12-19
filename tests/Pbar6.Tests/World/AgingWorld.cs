using Pbar6.Core.Scripts;
using Pbar6.Core.Values;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Schemas;
using Pbar6.Scripting;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.World;

public sealed class AgingWorld : IAsyncDisposable
{
    private const int Months = 12;
    private const int MonthsWithOwnIndex = 3;

    private static readonly DateTime Now = DateTime.UtcNow;

    private AgingWorld(TestWorld inner, IReadOnlyList<Order> orders) => (Inner, Orders) = (inner, orders);

    public TestWorld Inner { get; }

    public IReadOnlyList<Order> Orders { get; }

    public static async Task<AgingWorld> Create(int orderCount)
    {
        var inner = await TestWorld.Create(orderCount);
        var firstMonth = new DateTime(Now.Year, Now.Month, 1, 12, 0, 0, DateTimeKind.Utc).AddMonths(1 - Months);
        var orders = inner.OriginalOrders.Values.OrderBy(order => order.OrderId).Select((order, position) => order with { CreatedAt = firstMonth.AddMonths(position * Months / orderCount) }).ToList();
        foreach (var order in orders) await inner.Tables.Save(order, CancellationToken.None);
        var world = new AgingWorld(inner, orders);
        await inner.Index.DeleteIndex(inner.Index.MainIndex);
        foreach (var group in orders.GroupBy(world.FindHome))
        {
            await inner.Index.CreateIndex(group.Key);
            await inner.Index.Fill(group.Key, group);
        }
        return world;
    }

    public string LastIndex(string version) => Inner.Index.NameMonth(version, Now.Year, Now.Month);

    public string FindHome(Order order) => order.CreatedAt >= new DateTime(Now.Year, Now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - MonthsWithOwnIndex)
        ? Inner.Index.NameMonth(NewSchema.OldVersion, order.CreatedAt.Year, order.CreatedAt.Month)
        : Inner.Index.NameKind(NewSchema.OldVersion, order.Kind, order.CreatedAt.Year);

    public async Task Lose(Func<Order, bool> isLost)
    {
        foreach (var order in Orders.Where(isLost)) await Inner.Index.RemoveFrom(FindHome(order), order.OrderId.ToString());
    }

    public ReflowScript CreateScript(WriteMode mode, string? newNote = null)
    {
        var flow = Reflow.Table<Order>("ORDERS").Set(order => order.Note, order => newNote ?? order.Note);
        var definition = (mode == WriteMode.Upsert ? flow.Upsert() : flow.InsertMissing()).Definition;
        return Inner.CreateScript(definition, onlyIndex: true, index: Connect());
    }

    public async Task ExpectEveryOrderAtHome(string versionOfLastMonth)
    {
        foreach (var group in Orders.GroupBy(FindHome))
        {
            var name = group.Key == LastIndex(NewSchema.OldVersion) ? LastIndex(versionOfLastMonth) : group.Key;
            var documents = await Inner.Index.ReadAll(name);
            Expect.That(documents.Keys.ToHashSet().SetEquals(group.Select(order => order.OrderId.ToString())), $"{name} to hold its {group.Count()} orders, but it holds {documents.Count}");
            var isNewSchema = name == LastIndex(NewSchema.Version);
            foreach (var order in group)
            {
                var expected = OrderDocuments.ToOldDocument(order);
                var stored = (JsonObject)documents[order.OrderId.ToString()].DeepClone();
                stored.Remove("country");
                stored.Remove("risk");
                stored.Remove("geo");
                Expect.That(JsonValues.AreSame(isNewSchema ? NewSchema.Convert(expected) : expected, stored), $"order {order.OrderId} to be whole in {name}, but it is {stored.ToJsonString()}");
            }
        }
    }

    public ValueTask DisposeAsync() => Inner.DisposeAsync();

    private ElasticsearchIndex Connect()
    {
        var naming = new IndexNaming(
        [
            new IndexNameRule(new IndexNamePattern(Inner.Index.NameMonth("{version}", 0, 0).Replace("-0-00", "-{yyyy}-{mm}")), MonthsWithOwnIndex),
            new IndexNameRule(new IndexNamePattern(Inner.Index.NameKind("{version}", "{kind}", 0).Replace("-{kind}-0", "-{kind}-{yyyy}"))),
        ]);
        var schemas = new IndexSchemas(naming, NewSchema.Schemas);
        var family = new IndexFamilyReader(Inner.Search, Inner.Index.ReadAlias, naming);
        return new ElasticsearchIndex(Inner.Search, Inner.Index.ReadAlias, family, schemas,
            new NextIndexFollower(new CurrentDocumentCopier(Inner.Search, family, schemas), schemas), new PlaceByDocument(naming, new DocumentHomeFinder(naming, "createdAt", new CalculatedNameParts([]), TimeProvider.System), Inner.Index.ReadAlias));
    }
}
