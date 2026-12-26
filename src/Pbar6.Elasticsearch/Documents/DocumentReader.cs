using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Documents;

public sealed class DocumentReader(ElasticsearchClient client, IIndexFinder indices, IndexSchemas schemas)
{
    private const int FewIndices = 10;
    private const int IdsPerSearch = 2_000;

    public async Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation)
    {
        if (ids.Count == 0) return new Dictionary<string, StoredRecord>();
        var used = await indices.FindIndices(cancellation);
        while (true)
        {
            var records = used.Count <= FewIndices ? await ReadFrom(used, ids, fields, cancellation) : await FindAndRead(used, ids, fields, cancellation);
            if (ids.All(records.ContainsKey)) return records;
            var current = await indices.FindIndicesNow(cancellation);
            if (current.SequenceEqual(used)) return records;
            used = current;
        }
    }

    private async Task<IReadOnlyDictionary<string, StoredRecord>> FindAndRead(IReadOnlyList<string> usedIndices, IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation)
    {
        var places = new List<(string Index, string Id)>();
        foreach (var part in ids.Chunk(IdsPerSearch)) places.AddRange(await FindPlaces(part, cancellation));
        var found = await Read(places, fields, cancellation);
        var missing = ids.Where(id => !found.ContainsKey(id)).ToList();
        return missing.Count == 0 ? found : found.Concat(await ReadFrom(usedIndices, missing, fields, cancellation)).ToDictionary(record => record.Key, record => record.Value);
    }

    private async Task<IEnumerable<(string Index, string Id)>> FindPlaces(IReadOnlyList<string> ids, CancellationToken cancellation)
    {
        var request = new JsonObject
        {
            ["size"] = 2 * ids.Count,
            ["sort"] = new JsonArray(new JsonObject { ["_doc"] = "asc" }),
            ["track_total_hits"] = false,
            ["_source"] = false,
            ["query"] = new JsonObject { ["ids"] = new JsonObject { ["values"] = new JsonArray([.. ids.Select(id => JsonValue.Create(id))]) } },
        };
        return (await client.Post($"{indices.Address}/_search", request, cancellation))["hits"]!["hits"]!.AsArray().Select(hit => (hit!["_index"]!.GetValue<string>(), hit["_id"]!.GetValue<string>()));
    }

    private Task<IReadOnlyDictionary<string, StoredRecord>> ReadFrom(IReadOnlyList<string> usedIndices, IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) =>
        Read((from index in usedIndices from id in ids select (index, id)).ToList(), fields, cancellation);

    private async Task<IReadOnlyDictionary<string, StoredRecord>> Read(IReadOnlyList<(string Index, string Id)> places, FieldSelection fields, CancellationToken cancellation)
    {
        var records = new Dictionary<string, StoredRecord>();
        if (places.Count == 0) return records;
        var requested = new JsonArray([.. places.Select(place => DescribeRequestedDocument(place.Index, place.Id, fields))]);
        var response = await client.Post("_mget", new JsonObject { ["docs"] = requested }, cancellation);
        foreach (var document in response["docs"]!.AsArray().Select(document => document!.AsObject()))
        {
            EnsureAnswered(document);
            if (document["found"]?.GetValue<bool>() != true) continue;
            var record = ReadDocument(document);
            records[record.Id] = records.TryGetValue(record.Id, out var other) ? other with { Problem = DescribeTwins(other.ChangeMarker, record.ChangeMarker) } : record;
        }
        return records;
    }

    public StoredRecord ReadDocument(JsonObject document)
    {
        var index = document["_index"]!.GetValue<string>();
        return new StoredRecord(
            document["_id"]!.GetValue<string>(),
            schemas.ToCommonNames(index, (JsonObject)(document["_source"]?.DeepClone() ?? new JsonObject())),
            new IndexPosition(index, document["_seq_no"]!.GetValue<long>(), document["_primary_term"]!.GetValue<long>()));
    }

    private JsonObject DescribeRequestedDocument(string index, string id, FieldSelection fields)
    {
        var document = new JsonObject { ["_index"] = index, ["_id"] = id };
        if (fields.Names is { } names) document["_source"] = new JsonArray([.. names.Select(name => JsonValue.Create(schemas.ToStoredName(index, name)))]);
        return document;
    }

    private static void EnsureAnswered(JsonObject document)
    {
        if (document["error"] is not JsonObject error) return;
        throw new TransientProblemException($"{document["_index"]} could not be read: {error["reason"]}");
    }

    public static string DescribeTwins(object first, object second) =>
        $"it exists in two indices, {((IndexPosition)first).Index} and {((IndexPosition)second).Index}. Is a job moving it right now? Then do it again when the job is done";
}
