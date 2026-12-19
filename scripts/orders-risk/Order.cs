public sealed record Order
{
    public long OrderId { get; init; }
    public string? Kind { get; init; }
    public double Amount { get; init; }
    public string? Risk { get; init; }
    public DateTime CreatedAt { get; init; }
}
