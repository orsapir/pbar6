public sealed record Customer
{
    public long CustomerId { get; init; }
    public string Country { get; init; } = "";
}
