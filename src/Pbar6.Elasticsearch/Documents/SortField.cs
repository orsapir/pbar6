using System.Globalization;

namespace Pbar6.Elasticsearch.Documents;

public sealed record SortField(string Name, bool IsNumber)
{
    public JsonNode ToValue(string id) => IsNumber ? JsonValue.Create(long.Parse(id, CultureInfo.InvariantCulture)) : JsonValue.Create(id);
}
