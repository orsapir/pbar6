public sealed record Order
{
    public long OrderId { get; init; }
    public long CustomerId { get; init; }
    public string? Country { get; init; }
    public DateTime CreatedAt { get; init; }
}
