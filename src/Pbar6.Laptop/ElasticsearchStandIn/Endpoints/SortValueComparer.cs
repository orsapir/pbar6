namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class SortValueComparer : IComparer<JsonNode?>
{
    public static readonly SortValueComparer Instance = new();

    public int Compare(JsonNode? left, JsonNode? right) =>
        left!.GetValueKind() == JsonValueKind.Number
            ? decimal.Parse(left.ToJsonString()).CompareTo(decimal.Parse(right!.ToJsonString()))
            : string.CompareOrdinal(left.GetValue<string>(), right!.GetValue<string>());
}
