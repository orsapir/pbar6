using Pbar6.Laptop.ElasticsearchStandIn.Documents;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class MultiGetEndpoint(DocumentStore documents)
{
    private const int PrimaryTerm = 1;

    public JsonObject Execute(JsonObject request) => new() { ["docs"] = new JsonArray([.. request["docs"]!.AsArray().Select(item => Find(item!.AsObject()))]) };

    private JsonObject Find(JsonObject requested)
    {
        var index = requested["_index"]!.GetValue<string>();
        var id = requested["_id"]!.GetValue<string>();
        if (documents.Find(index, id) is not { } document) return DescribeAbsence(index, id);
        var source = (JsonObject)document.Source.DeepClone();
        if (requested["_source"] is JsonArray paths) source = SelectFields(source, paths.Select(path => path!.GetValue<string>()).ToList());
        return new JsonObject { ["_index"] = index, ["_id"] = id, ["found"] = true, ["_seq_no"] = document.SequenceNumber, ["_primary_term"] = PrimaryTerm, ["_source"] = source };
    }

    private JsonObject DescribeAbsence(string index, string id) => documents.FindIndices(index).Count == 0
        ? new JsonObject { ["_index"] = index, ["_id"] = id, ["error"] = new JsonObject { ["type"] = "index_not_found_exception", ["reason"] = $"no such index [{index}]" } }
        : new JsonObject { ["_index"] = index, ["_id"] = id, ["found"] = false };

    private static JsonObject SelectFields(JsonObject source, IReadOnlyList<string> paths)
    {
        var selected = new JsonObject();
        foreach (var (name, value) in source)
        {
            var innerPaths = paths.Where(path => path.StartsWith(name + ".", StringComparison.Ordinal)).Select(path => path[(name.Length + 1)..]).ToList();
            if (paths.Contains(name)) selected[name] = value?.DeepClone();
            else if (innerPaths.Count > 0 && value is JsonObject child) selected[name] = SelectFields(child, innerPaths);
        }
        return selected;
    }
}
