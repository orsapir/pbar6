using Pbar6.Laptop.ElasticsearchStandIn.Documents;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class SearchEndpoint(DocumentStore documents)
{
    private const int PrimaryTerm = 1;
    private const string InIndexOrder = "_doc";

    public JsonObject Execute(string names, JsonObject request)
    {
        var sortField = request["sort"]![0]!.AsObject().Single().Key;
        var query = request["query"]?.AsObject();
        var withFields = request["_source"] is not JsonValue;
        var wantedIds = (query?["ids"]?["values"] as JsonArray)?.Select(id => id!.GetValue<string>()).ToHashSet();
        var hits = names.Split(',').SelectMany(documents.FindIndices).Distinct()
            .SelectMany(index => documents.ReadAllWithPosition(index).Select(entry => (Index: index, entry.Id, entry.Document, SortValue: sortField == InIndexOrder ? entry.Document.SequenceNumber : entry.Document.Source[sortField])))
            .Where(entry => entry.SortValue is not null && (wantedIds?.Contains(entry.Id) ?? QueryMatcher.Matches(entry.Document.Source, query)))
            .OrderBy(entry => entry.SortValue, SortValueComparer.Instance)
            .Take(request["size"]!.GetValue<int>())
            .Select(entry => Describe(entry.Index, entry.Id, entry.Document, withFields));
        return new JsonObject { ["hits"] = new JsonObject { ["hits"] = new JsonArray([.. hits]) } };
    }

    public JsonObject Count(string alias, JsonObject? query) => new() { ["count"] = documents.FindIndices(alias).Sum(index => documents.ReadAllWithPosition(index).LongCount(entry => QueryMatcher.Matches(entry.Document.Source, query))) };

    private static JsonObject Describe(string index, string id, StandInDocument document, bool withFields)
    {
        var hit = new JsonObject { ["_index"] = index, ["_id"] = id, ["_seq_no"] = document.SequenceNumber, ["_primary_term"] = PrimaryTerm };
        if (withFields) hit["_source"] = document.Source.DeepClone();
        return hit;
    }
}
