using System.Globalization;
using Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

namespace Pbar6.Laptop.ElasticsearchStandIn.Documents;

public static class QueryMatcher
{
    private const string Milliseconds = "epoch_millis";

    public static bool Matches(JsonObject document, JsonObject? query) => query?.SingleOrDefault() switch
    {
        null or { Key: null } or { Key: "match_all" } => true,
        { Key: "range", Value: JsonObject range } => IsWithin(document, range.Single()),
        { Key: "bool", Value: JsonObject parts } => ListParts(parts, "filter").All(part => Matches(document, part)) && (parts["should"] is null || ListParts(parts, "should").Any(part => Matches(document, part))),
        var other => throw new NotSupportedException($"The stand-in does not know the query '{other?.Key}'."),
    };

    private static IEnumerable<JsonObject> ListParts(JsonObject parts, string name) => (parts[name]?.AsArray() ?? []).Select(part => (JsonObject)part!);

    private static bool IsWithin(JsonObject document, KeyValuePair<string, JsonNode?> range)
    {
        var limits = (JsonObject)range.Value!;
        if (ReadValue(document, range.Key) is not { } stored) return false;
        var value = limits["format"]?.GetValue<string>() == Milliseconds ? ToMilliseconds(stored) : stored;
        return IsFine(value, limits["gt"], result => result > 0) && IsFine(value, limits["gte"], result => result >= 0) && IsFine(value, limits["lt"], result => result < 0) && IsFine(value, limits["lte"], result => result <= 0);
    }

    private static bool IsFine(JsonNode value, JsonNode? limit, Func<int, bool> decide) => limit is null || decide(SortValueComparer.Instance.Compare(value, limit));

    private static JsonNode? ReadValue(JsonNode? document, string path) => path.Split('.').Aggregate(document, (node, name) => (node as JsonObject)?[name]);

    private static JsonNode ToMilliseconds(JsonNode value) => value.GetValueKind() == JsonValueKind.Number
        ? value
        : JsonValue.Create(DateTimeOffset.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUnixTimeMilliseconds());
}
