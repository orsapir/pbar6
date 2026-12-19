using Pbar6.Elasticsearch.Naming.Calculating;

namespace Pbar6.IndexNames;

public sealed class OrderSize : ICalculatedNamePart
{
    private const double SmallestLargeAmount = 500;

    public string Name => "size";

    public string? Calculate(JsonObject document, DateTime utcNow) => document["amount"]?.GetValue<double>() switch
    {
        null => null,
        >= SmallestLargeAmount => "large",
        _ => "small",
    };
}
