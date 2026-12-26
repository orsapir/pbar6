using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class MoveFinder(ElasticsearchIndex index)
{
    private const int DocumentsToAskFor = 200;

    public async Task<string?> FindRunning(IndexFamily family, CancellationToken cancellation)
    {
        var now = DateTime.UtcNow;
        var targets = family.Readable.ToDictionary(from => from, from => family.Readable.Concat(family.Others).Where(to => index.Family.Naming.MayMove(from, to, now)).ToList());
        var leaving = targets.Where(entry => entry.Value.Count > 0).Select(entry => entry.Key).ToList();
        if (leaving.Count == 0) return null;

        var sample = await index.Client.Post($"{string.Join(',', leaving)}/_search?ignore_unavailable=true", new JsonObject { ["size"] = DocumentsToAskFor, ["sort"] = new JsonArray(new JsonObject { ["_doc"] = "asc" }), ["_source"] = false }, cancellation);
        var copies = (from hit in sample["hits"]!["hits"]!.AsArray()
                      let id = hit!["_id"]!.GetValue<string>()
                      let home = hit["_index"]!.GetValue<string>()
                      from target in targets[home]
                      select (Id: id, From: home, To: target)).ToList();
        if (copies.Count == 0) return null;
        var answer = await index.Client.Post("_mget", new JsonObject { ["docs"] = new JsonArray([.. copies.Select(copy => new JsonObject { ["_index"] = copy.To, ["_id"] = copy.Id, ["_source"] = false })]) }, cancellation);
        var found = copies.Zip(answer["docs"]!.AsArray()).FirstOrDefault(pair => pair.Second!["found"]?.GetValue<bool>() == true);
        return found.Second is null ? null : $"a job is moving documents from {found.First.From} to {found.First.To}";
    }
}
