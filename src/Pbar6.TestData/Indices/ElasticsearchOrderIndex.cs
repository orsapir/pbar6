using System.Net.Http.Headers;
using Pbar6.TestData.Orders;

namespace Pbar6.TestData.Indices;

public sealed class ElasticsearchOrderIndex(HttpClient http, string prefix, string refreshInterval = "-1") : IOrderIndex
{
    private const int DocumentsPerRequest = 5_000;

    private const string ConvertToNewSchema =
        "if (ctx._source.containsKey('country')) { ctx._source.geo = ['country': ctx._source.remove('country')]; } if (ctx._source.containsKey('kind')) { ctx._source.channel = ctx._source.remove('kind'); }";

    private string DescribeSettings(string index) => $$"""
        { "settings": { "number_of_shards": 1, "number_of_replicas": 0, "refresh_interval": "{{refreshInterval}}" },
          "mappings": { "properties": { "createdAt": { "type": "date" }, {{(index.Contains($"-{NewSchema.Version}-") ? NewFields : OldFields)}}, "risk": { "type": "keyword" }, "note": { "type": "text" } } } }
        """;

    private const string OldFields = """
        "kind": { "type": "keyword" }, "country": { "type": "keyword" }
        """;

    private const string NewFields = """
        "channel": { "type": "keyword" }, "geo": { "properties": { "country": { "type": "keyword" } } }
        """;

    public string ReadAlias => $"{prefix}-read-orders";

    public string MainIndex => $"{prefix}-orders-v4-2026-q4";

    public string OlderIndex => $"{prefix}-orders-v4-2026-q3";

    public string NextIndex => $"{prefix}-orders-v5-2026-q4";

    public string NamePattern => prefix + "-orders-{version}-{yyyy}-q{quarter}";

    public string NameMonth(string version, int year, int month) => $"{prefix}-orders-{version}-{year}-{month:00}";

    public string NameKind(string version, string kind, int year) => $"{prefix}-orders-{version}-{kind}-{year}";

    public async Task CreateIndex(string index)
    {
        await CreateIndexWithoutAlias(index);
        await Send(HttpMethod.Put, $"{index}/_alias/{ReadAlias}", "{}");
    }

    public Task CreateIndexWithoutAlias(string index) => Send(HttpMethod.Put, index, DescribeSettings(index));

    public async Task Fill(string index, IEnumerable<Order> orders)
    {
        foreach (var part in orders.Chunk(DocumentsPerRequest))
        {
            var lines = part.Select(order => $"{{\"index\":{{\"_index\":\"{index}\",\"_id\":\"{order.OrderId}\"}}}}\n{OrderDocuments.ToOldDocument(order).ToJsonString()}\n");
            await Send(HttpMethod.Post, "_bulk", string.Concat(lines), "application/x-ndjson");
        }
        await Refresh(index);
    }

    public Task Put(string index, string id, JsonObject document) => Send(HttpMethod.Put, $"{index}/_doc/{id}", document.ToJsonString());

    public Task Remove(string id) => RemoveFrom(MainIndex, id);

    public Task RemoveFrom(string index, string id) => Send(HttpMethod.Delete, $"{index}/_doc/{id}", null);

    public Task Refresh() => Refresh(MainIndex);

    public async Task<IReadOnlyDictionary<string, JsonObject>> ReadAll(string index)
    {
        await Refresh(index);
        var documents = new Dictionary<string, JsonObject>();
        JsonNode? after = null;
        while (true)
        {
            var query = new JsonObject { ["size"] = DocumentsPerRequest, ["sort"] = new JsonArray(new JsonObject { ["orderId"] = "asc" }) };
            if (after is not null) query["search_after"] = after.DeepClone();
            var hits = (await Send(HttpMethod.Post, $"{index}/_search", query.ToJsonString()))["hits"]!["hits"]!.AsArray();
            if (hits.Count == 0) return documents;
            foreach (var hit in hits) documents[hit!["_id"]!.GetValue<string>()] = (JsonObject)hit["_source"]!.DeepClone();
            after = hits[^1]!["sort"];
        }
    }

    public async Task<long> Count(string index)
    {
        await Refresh(index);
        return (await Send(HttpMethod.Get, $"{index}/_count", null))["count"]!.GetValue<long>();
    }

    public Task CopyAll(string oldIndex, string newIndex) => Send(HttpMethod.Post, "_reindex?refresh=true", new JsonObject
    {
        ["source"] = new JsonObject { ["index"] = oldIndex, ["size"] = DocumentsPerRequest / 10 },
        ["dest"] = new JsonObject { ["index"] = newIndex },
        ["script"] = new JsonObject { ["source"] = ConvertToNewSchema },
    }.ToJsonString());

    public Task SwitchAlias(string oldIndex, string newIndex) => Send(HttpMethod.Post, "_aliases", new JsonObject
    {
        ["actions"] = new JsonArray(
            new JsonObject { ["remove"] = new JsonObject { ["index"] = oldIndex, ["alias"] = ReadAlias } },
            new JsonObject { ["add"] = new JsonObject { ["index"] = newIndex, ["alias"] = ReadAlias } }),
    }.ToJsonString());

    public Task DeleteIndex(string index) => Send(HttpMethod.Delete, $"{index}?ignore_unavailable=true", null);

    public Task AllowWriting(string index, bool isAllowed) => Send(HttpMethod.Put, $"{index}/_settings", new JsonObject { ["index.blocks.write"] = !isAllowed }.ToJsonString());

    public Task RefuseNewFields(string index) => Send(HttpMethod.Put, $"{index}/_mapping", new JsonObject { ["dynamic"] = "strict" }.ToJsonString());

    public async Task DeleteAll()
    {
        foreach (var (index, _) in await Send(HttpMethod.Get, $"{prefix}-orders-*/_alias", null)) await DeleteIndex(index);
    }

    private Task Refresh(string index) => Send(HttpMethod.Post, $"{index}/_refresh", null);

    private async Task<JsonObject> Send(HttpMethod method, string path, string? body, string contentType = "application/json")
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : new StringContent(body, new MediaTypeHeaderValue(contentType)) };
        using var response = await http.SendAsync(request);
        var answer = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode && response.StatusCode != System.Net.HttpStatusCode.NotFound) throw new InvalidOperationException(answer);
        return (JsonObject)JsonNode.Parse(answer)!;
    }
}
