using Pbar6.Laptop.ElasticsearchStandIn.Documents;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class SearchEndpoint(DocumentStore documents)
{
    private const int PrimaryTerm = 1;
    private const string InIndexOrder = "_doc";

    public JsonObject Execute(string alias, JsonObject request)
    {
        var sortField = request["sort"]![0]!.AsObject().Single().Key;
        var limits = request["query"]?["range"]?[sortField]?.AsObject();
        var withFields = request["_source"] is not JsonValue;
        var hits = documents.FindIndices(alias)
            .SelectMany(index => documents.ReadAllWithPosition(index).Select(entry => (Index: index, entry.Id, entry.Document, SortValue: sortField == InIndexOrder ? entry.Document.SequenceNumber : entry.Document.Source[sortField])))
            .Where(entry => entry.SortValue is not null && IsWithin(entry.SortValue, limits))
            .OrderBy(entry => entry.SortValue, SortValueComparer.Instance)
            .Take(request["size"]!.GetValue<int>())
            .Select(entry => Describe(entry.Index, entry.Id, entry.Document, withFields));
        return new JsonObject { ["hits"] = new JsonObject { ["hits"] = new JsonArray([.. hits]) } };
    }

    private static bool IsWithin(JsonNode value, JsonObject? limits) =>
        (limits?["gt"] is not { } lower || SortValueComparer.Instance.Compare(value, lower) > 0)
        && (limits?["lte"] is not { } upper || SortValueComparer.Instance.Compare(value, upper) <= 0);

    private static JsonObject Describe(string index, string id, StandInDocument document, bool withFields)
    {
        var hit = new JsonObject { ["_index"] = index, ["_id"] = id, ["_seq_no"] = document.SequenceNumber, ["_primary_term"] = PrimaryTerm };
        if (withFields) hit["_source"] = document.Source.DeepClone();
        return hit;
    }
}
