using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Documents;

public sealed class DocumentReader(ElasticsearchClient client, IIndexFinder indices, IndexSchemas schemas)
{
    public async Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation)
    {
        if (ids.Count == 0) return new Dictionary<string, StoredRecord>();
        var used = await indices.FindIndices(cancellation);
        while (true)
        {
            var records = await ReadFrom(used, ids, fields, cancellation);
            if (ids.All(records.ContainsKey)) return records;
            var current = await indices.FindIndicesNow(cancellation);
            if (current.SequenceEqual(used)) return records;
            used = current;
        }
    }

    private async Task<IReadOnlyDictionary<string, StoredRecord>> ReadFrom(IReadOnlyList<string> usedIndices, IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation)
    {
        var records = new Dictionary<string, StoredRecord>();
        var requested = new JsonArray();
        foreach (var index in usedIndices)
            foreach (var id in ids)
                requested.Add(DescribeRequestedDocument(index, id, fields));

        var response = await client.Post("_mget", new JsonObject { ["docs"] = requested }, cancellation);
        foreach (var document in response["docs"]!.AsArray().Select(document => document!.AsObject()))
        {
            EnsureAnswered(document);
            if (document["found"]?.GetValue<bool>() != true) continue;
            var record = ReadDocument(document);
            records[record.Id] = records.TryGetValue(record.Id, out var other) ? other with { Problem = DescribeDuplicate(other, record) } : record;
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

    private static string DescribeDuplicate(StoredRecord first, StoredRecord second) =>
        $"it exists in two indices, {((IndexPosition)first.ChangeMarker).Index} and {((IndexPosition)second.ChangeMarker).Index}";
}
