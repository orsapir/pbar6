namespace Pbar6.TestData.Orders;

public sealed record Customer
{
    public long CustomerId { get; init; }
    public string Name { get; init; } = "";
    public string Country { get; init; } = "";
    public string Segment { get; init; } = "";
}
