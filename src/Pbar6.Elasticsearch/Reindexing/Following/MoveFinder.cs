using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class MoveFinder(ElasticsearchIndex index)
{
    private const int IndicesPerSearch = 40;
    private const int DocumentsPerSearch = 200;

    public async Task<string?> FindRunning(IndexFamily family, CancellationToken cancellation)
    {
        var now = DateTime.UtcNow;
        var targets = family.Readable.ToDictionary(from => from, from => family.Readable.Concat(family.Others).Where(to => index.Family.Naming.MayMove(from, to, now)).ToList());
        foreach (var leaving in targets.Where(entry => entry.Value.Count > 0).Select(entry => entry.Key).Chunk(IndicesPerSearch))
            if (await FindTwin(leaving, targets, cancellation) is { } twin) return $"a job is moving documents from {twin.From} to {twin.To}";
        return null;
    }

    private async Task<(string From, string To)?> FindTwin(IReadOnlyList<string> leaving, Dictionary<string, List<string>> targets, CancellationToken cancellation)
    {
        var sample = await index.Client.Post($"{string.Join(',', leaving)}/_search?ignore_unavailable=true", new JsonObject { ["size"] = DocumentsPerSearch, ["sort"] = new JsonArray(new JsonObject { ["_doc"] = "asc" }), ["_source"] = false }, cancellation);
        var copies = (from hit in sample["hits"]!["hits"]!.AsArray()
                      let id = hit!["_id"]!.GetValue<string>()
                      let home = hit["_index"]!.GetValue<string>()
                      from target in targets[home]
                      select (Id: id, From: home, To: target)).ToList();
        if (copies.Count == 0) return null;
        var answer = await index.Client.Post("_mget", new JsonObject { ["docs"] = new JsonArray([.. copies.Select(copy => new JsonObject { ["_index"] = copy.To, ["_id"] = copy.Id, ["_source"] = false })]) }, cancellation);
        return copies.Zip(answer["docs"]!.AsArray()).Where(pair => pair.Second!["found"]?.GetValue<bool>() == true).Select(pair => ((string, string)?)(pair.First.From, pair.First.To)).FirstOrDefault();
    }
}
