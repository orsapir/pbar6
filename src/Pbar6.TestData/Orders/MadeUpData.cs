namespace Pbar6.TestData.Orders;

public static class MadeUpData
{
    public const int CustomerCount = 200;
    public const int ProductCount = 300;

    private static readonly string[] Countries = ["DE", "IL", "US", "FR", "JP"];
    private static readonly string[] Segments = ["private", "business", "public"];
    private static readonly string[] Categories = ["books", "garden", "kitchen", "music", "sport", "toys"];
    private static readonly string[] Brands = ["Alma", "Borea", "Cedar", "Delfin"];
    private static readonly string[] Notes = ["leave at the door", "gift", "Übergröße", "שלום", "🎁 wrap it", "42", "it's \"quoted\"; -- and odd"];
    private static readonly DateTime FirstOrderTime = new(2026, 12, 1, 10, 15, 30, 123, DateTimeKind.Utc);

    public static IEnumerable<Customer> CreateCustomers() =>
        Enumerable.Range(1, CustomerCount).Select(id => new Customer { CustomerId = id, Name = $"Customer {id}", Country = CountryOf(id), Segment = Segments[id % Segments.Length] });

    public static IEnumerable<Product> CreateProducts() =>
        Enumerable.Range(1, ProductCount).Select(id => new Product { ProductId = id, Name = $"Product {id}", Category = Categories[id % Categories.Length], Brand = Brands[id % Brands.Length], WeightInGrams = 50 + id * 7 });

    public static string CountryOf(long customerId) => Countries[customerId % Countries.Length];

    public static IEnumerable<Order> CreateOrders(int count, int seed)
    {
        var random = new Random(seed);
        for (var number = 1; number <= count; number++)
            yield return new Order
            {
                OrderId = number * 10L,
                CustomerId = random.Next(1, CustomerCount + 1),
                ProductId = number % ProductCount + 1,
                Kind = random.Next(8) == 0 ? "test" : "web",
                Amount = Math.Round(random.NextDouble() * 900 + 0.01, 2) + 0.001,
                CreatedAt = FirstOrderTime.AddMilliseconds(number * 61_007L),
                Paid = random.Next(2) == 0,
                Note = random.Next(3) == 0 ? null : Notes[random.Next(Notes.Length)],
            };
    }
}
