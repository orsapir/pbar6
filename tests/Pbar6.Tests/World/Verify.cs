using Pbar6.Core.Values;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.World;

public static class Verify
{
    public static async Task EveryOrderIs(TestWorld world, Func<Order, Order> expect)
    {
        var rows = await world.ReadOrders();
        var documents = await world.ReadDocuments();
        Expect.Equal(world.OriginalOrders.Count, rows.Count, "number of rows");
        Expect.Equal(world.OriginalOrders.Count, documents.Count, "number of documents");
        foreach (var (id, original) in world.OriginalOrders)
        {
            var expected = expect(original);
            Expect.Equal(expected, rows[id], $"row {id}");
            var changedFields = new[] { (Name: "country", Value: expected.Country), (Name: "risk", Value: expected.Risk) }.Where(field => field.Value is not null);
            var expectedDocument = OrderDocuments.ToOldDocument(expected);
            foreach (var (name, value) in changedFields) expectedDocument[name] = value;
            Expect.That(JsonValues.AreSame(expectedDocument, documents[id]), $"document {id} to be {expectedDocument.ToJsonString()}, but it is {documents[id].ToJsonString()}");
        }
    }

    public static Task NothingChanged(TestWorld world) => EveryOrderIs(world, order => order);

    public static Task EveryCountryIsFilled(TestWorld world) => EveryOrderIs(world, WithCountry);

    public static Order WithCountry(Order order) => order with { Country = MadeUpData.CountryOf(order.CustomerId) };
}
