using System.Text;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Requests;

public sealed class BulkRequest(IndexSchemas schemas)
{
    private readonly StringBuilder lines = new();

    public string Body => lines.ToString();

    public int Length => lines.Length;

    public void Update(RecordChange change)
    {
        AddLine(new JsonObject { ["update"] = DescribeSeenRecord(change.Seen!) });
        AddLine(new JsonObject { ["doc"] = schemas.ToStoredNames(FindIndex(change.Seen!), change.NewValues) });
    }

    public void Replace(StoredRecord seen, JsonObject wholeRecord)
    {
        AddLine(new JsonObject { ["index"] = DescribeSeenRecord(seen) });
        AddLine(schemas.ToStoredNames(FindIndex(seen), wholeRecord));
    }

    public void Add(string id, JsonObject wholeRecord, PlaceForNewRecords place)
    {
        var description = new JsonObject { ["_index"] = place.Address, ["_id"] = id };
        if (place.MustBeAlias) description["require_alias"] = true;
        AddLine(new JsonObject { ["create"] = description });
        AddLine(schemas.ToStoredNames(place.Index, wholeRecord));
    }

    public void Remove(StoredRecord seen) => AddLine(new JsonObject { ["delete"] = DescribeSeenRecord(seen) });

    private void AddLine(JsonObject line) => lines.Append(line.ToJsonString(ElasticsearchValueFormat.Default.SerializerOptions)).Append('\n');

    private static string FindIndex(StoredRecord seen) => ((IndexPosition)seen.ChangeMarker).Index;

    private static JsonObject DescribeSeenRecord(StoredRecord seen)
    {
        var position = (IndexPosition)seen.ChangeMarker;
        return new JsonObject { ["_index"] = position.Index, ["_id"] = seen.Id, ["if_seq_no"] = position.SequenceNumber, ["if_primary_term"] = position.PrimaryTerm };
    }
}
