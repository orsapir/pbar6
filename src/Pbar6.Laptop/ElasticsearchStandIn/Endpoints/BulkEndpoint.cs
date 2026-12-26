using Pbar6.Laptop.ElasticsearchStandIn.Documents;
using Pbar6.Laptop.ElasticsearchStandIn.Faults;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class BulkEndpoint(DocumentStore documents, IStandInFaults faults)
{
    private const int Ok = 200;
    private const int Created = 201;
    private const int Forbidden = 403;
    private const int NotFound = 404;
    private const int Conflict = 409;
    private const int Busy = 429;

    public JsonObject Execute(string body)
    {
        var lines = new Queue<string>(body.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        var items = new JsonArray();
        while (lines.TryDequeue(out var line))
        {
            var (action, description) = ((JsonObject)JsonNode.Parse(line)!).Single();
            var content = action == "delete" ? null : (JsonObject)JsonNode.Parse(lines.Dequeue())!;
            items.Add(new JsonObject { [action] = Execute(action, (JsonObject)description!, content) });
        }
        return new JsonObject { ["errors"] = false, ["items"] = items };
    }

    private JsonObject Execute(string action, JsonObject description, JsonObject? content)
    {
        var address = description["_index"]!.GetValue<string>();
        var id = description["_id"]!.GetValue<string>();
        var expected = description["if_seq_no"]?.GetValue<long>();
        var mustBeAlias = description["require_alias"]?.GetValue<bool>() == true;
        var index = documents.FindIndices(address) is [var only] ? only : address;
        if (mustBeAlias && index == address) return new JsonObject { ["_index"] = address, ["_id"] = id, ["status"] = NotFound };
        if (documents.IsReadOnly(index)) return new JsonObject { ["_index"] = index, ["_id"] = id, ["status"] = Forbidden, ["error"] = new JsonObject { ["type"] = "cluster_block_exception", ["reason"] = $"index [{index}] blocked by: [FORBIDDEN/8/index write (api)];" } };
        if (action != "delete") documents.CreateIndexIfMissing(index);
        return new JsonObject { ["_index"] = index, ["_id"] = id, ["status"] = faults.IsBusy(id) ? Busy : Apply(action, index, id, expected, content) };
    }

    private int Apply(string action, string index, string id, long? expected, JsonObject? content) => action switch
    {
        "create" => documents.TryCreate(index, id, faults.ChangeBeforeStoring(id, content!)) ? Created : Conflict,
        "delete" => documents.TryRemove(index, id, expected) ? Ok : Conflict,
        "index" => documents.TryReplace(index, id, expected, _ => faults.ChangeBeforeStoring(id, content!)) ? Ok : Conflict,
        _ => documents.Find(index, id) is null ? NotFound : documents.TryReplace(index, id, expected, source => faults.ChangeBeforeStoring(id, Merge(source, (JsonObject)content!["doc"]!))) ? Ok : Conflict,
    };

    private static JsonObject Merge(JsonObject source, JsonObject partial)
    {
        foreach (var (name, value) in partial)
            if (value is JsonObject partialChild && source[name] is JsonObject child) Merge(child, partialChild);
            else source[name] = value?.DeepClone();
        return source;
    }
}
