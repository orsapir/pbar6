using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents.Dates;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Documents;

public class ElasticsearchRecordSource(ElasticsearchClient client, IIndexFinder indices, string alias, IndexSchemas schemas, SortField sortField, bool refreshFirst = false, SearchDates? dates = null) : IDatedSource, IRemembersStructure
{
    private const int MostDocumentsPerSearch = 10_000;

    private readonly DocumentReader reader = new(client, indices, schemas);
    private readonly SearchDates chosenDates = dates ?? SearchDates.Everything;

    protected SortField Order => sortField;

    protected bool RefreshesFirst => refreshFirst;

    public IDatedSource UseDateField(string field) => With(chosenDates with { Field = field });

    public IDatedSource During(TimeWindow window) => With(chosenDates.During(alias, window));

    public async Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation)
    {
        var borders = new List<string>();
        var documents = 0L;
        var lastId = scope.AfterId;
        while (true)
        {
            var wanted = (int)Math.Min(MostDocumentsPerSearch, recordsPerRange - documents % recordsPerRange);
            var hits = await Search(new KeyRange(lastId, scope.UpToId), wanted, withFields: false, cancellation);
            documents += hits.Count;
            if (hits.Count > 0) lastId = ReadId(hits[^1]);
            if (hits.Count < wanted) break;
            if (documents % recordsPerRange == 0) borders.Add(lastId!);
        }
        if (borders.Count > 0 && borders[^1] == lastId) borders.RemoveAt(borders.Count - 1);
        string?[] edges = [scope.AfterId, .. borders, scope.UpToId];
        return new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), documents);
    }

    public async Task<long> CountAll(CancellationToken cancellation) =>
        (await client.Post($"{alias}/_count", new JsonObject { ["query"] = CreateQuery(KeyRange.Everything) }, cancellation))["count"]!.GetValue<long>();

    public async Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation)
    {
        var records = new List<SourceRecord>();
        var bytes = 0L;
        foreach (var hit in await Search(range, Math.Min(limit.Records, MostDocumentsPerSearch), withFields: true, cancellation))
        {
            records.Add(ToSourceRecord(reader.ReadDocument(hit)));
            bytes += hit.ToJsonString().Length * (long)sizeof(char);
            if (bytes >= limit.Bytes) break;
        }
        return records.GroupBy(record => record.Id).Select(MergeTwins).ToList();
    }

    public async Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation) =>
        (await reader.ReadByIds(ids, FieldSelection.WholeRecord, cancellation)).Values.Select(ToSourceRecord).ToList();

    public async Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) =>
        NextRecord.At((await Search(range, 1, withFields: false, cancellation)).Select(ReadId).FirstOrDefault());

    public void ForgetStructure() => indices.Forget();

    public Task ShowNewestRecords(CancellationToken cancellation) => client.Refresh(alias, cancellation);

    protected virtual IDatedSource With(SearchDates otherDates) => new ElasticsearchRecordSource(client, indices, alias, schemas, sortField, refreshFirst, otherDates);

    private JsonObject CreateQuery(KeyRange range)
    {
        var limits = new JsonObject();
        if (range.AfterId is not null) limits["gt"] = sortField.ToValue(range.AfterId);
        if (range.UpToId is not null) limits["lte"] = sortField.ToValue(range.UpToId);
        var ids = limits.Count == 0 ? null : new JsonObject { ["range"] = new JsonObject { [sortField.Name] = limits } };
        return (ids, chosenDates.ToQuery(schemas)) switch
        {
            (null, null) => new JsonObject { ["match_all"] = new JsonObject() },
            ({ } onlyIds, null) => onlyIds,
            (null, { } onlyDates) => onlyDates,
            var (both, wantedDates) => new JsonObject { ["bool"] = new JsonObject { ["filter"] = new JsonArray(both, wantedDates) } },
        };
    }

    private async Task<IReadOnlyList<JsonObject>> Search(KeyRange range, int size, bool withFields, CancellationToken cancellation)
    {
        var startsFromBeginning = range.AfterId is null;
        if (refreshFirst && startsFromBeginning) await client.Refresh(alias, cancellation);
        var request = new JsonObject
        {
            ["size"] = size,
            ["sort"] = new JsonArray(new JsonObject { [sortField.Name] = "asc" }),
            ["seq_no_primary_term"] = true,
            ["track_total_hits"] = false,
            ["query"] = CreateQuery(range),
        };
        if (!withFields) request["_source"] = false;
        var response = await client.Post($"{alias}/_search", request, cancellation);
        return response["hits"]!["hits"]!.AsArray().Select(hit => hit!.AsObject()).ToList();
    }

    private static SourceRecord MergeTwins(IEnumerable<SourceRecord> copies) =>
        copies.Take(2).ToList() is [var first, var second] ? first with { Problem = DocumentReader.DescribeTwins(first.ChangeMarker, second.ChangeMarker) } : copies.First();

    private static string ReadId(JsonObject hit) => hit["_id"]!.GetValue<string>();

    private static SourceRecord ToSourceRecord(StoredRecord record) => new(record.Id, record.Fields, record.ChangeMarker) { Problem = record.Problem };
}
