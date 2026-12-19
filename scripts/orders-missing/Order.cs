public sealed record Order
{
    public long OrderId { get; init; }
    public long CustomerId { get; init; }
    public long ProductId { get; init; }
    public string Kind { get; init; } = "";
    public double Amount { get; init; }
    public DateTime CreatedAt { get; init; }
    public bool Paid { get; init; }
    public string? Note { get; init; }
}
