namespace Pbar6.Elasticsearch.Naming.Calculating;

public interface ICalculatedNamePart
{
    string Name { get; }

    string? Calculate(JsonObject document, DateTime utcNow);
}
