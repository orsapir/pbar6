public sealed record Order
{
    public long OrderId { get; init; }
    public long ProductId { get; init; }
    public DateTime CreatedAt { get; init; }
}
