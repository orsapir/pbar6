using Pbar6.TestData.Orders;

namespace Pbar6.Tests.World.Disturbances;

public sealed class LiveTraffic(TestWorld world, Random random)
{
    private const int FewestOrders = 10;

    private readonly Dictionary<string, Order> expected = world.OriginalOrders.ToDictionary();

    public HashSet<string> TouchedIds { get; } = [];

    public IReadOnlyDictionary<string, Order> ExpectedOrders => expected;

    public async Task FlowUntil(Task end)
    {
        while (!end.IsCompleted)
        {
            var order = expected.Values.ElementAt(random.Next(expected.Count));
            var id = order.OrderId.ToString();
            TouchedIds.Add(id);
            if (random.Next(8) == 0 && expected.Count > FewestOrders) await Delete(id);
            else await Update(id, order with { CustomerId = random.Next(1, MadeUpData.CustomerCount + 1), Amount = random.Next(1, 900) + 0.5 });
            await Task.Delay(random.Next(1, 12));
        }
    }

    private async Task Delete(string id)
    {
        expected.Remove(id);
        await world.Tables.Delete(long.Parse(id), CancellationToken.None);
        await Task.Delay(random.Next(0, 3));
        await world.Index.Remove(id);
    }

    private async Task Update(string id, Order changed)
    {
        var order = Verify.WithCountry(changed);
        expected[id] = order;
        await world.Tables.Save(order, CancellationToken.None);
        await Task.Delay(random.Next(0, 3));
        await world.Index.Put(world.Index.MainIndex, id, OrderDocuments.ToDocument(order));
    }
}
