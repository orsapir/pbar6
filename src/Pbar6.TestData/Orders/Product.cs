namespace Pbar6.TestData.Orders;

public sealed record Product
{
    public long ProductId { get; init; }
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public string Brand { get; init; } = "";
    public long WeightInGrams { get; init; }
}
