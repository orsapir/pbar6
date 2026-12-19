public sealed record Order
{
    public long OrderId { get; init; }
    public long CustomerId { get; init; }
    public long ProductId { get; init; }
    public DateTime CreatedAt { get; init; }
}
