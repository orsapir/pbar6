using Pbar6.Core.Records.Writing;

namespace Pbar6.Elasticsearch.Requests;

public static class BulkResponse
{
    public static IEnumerable<IndexReply> ReadReplies(JsonObject response) => response["items"]!.AsArray().Select(ReadReply);

    private static IndexReply ReadReply(JsonNode? item)
    {
        var result = item!.AsObject().Single().Value!.AsObject();
        var id = result["_id"]!.GetValue<string>();
        return new IndexReply(result["_index"]!.GetValue<string>(), result["status"]!.GetValue<int>() switch
        {
            >= 200 and < 300 => new WriteReply(id, WriteOutcome.Written),
            404 or 409 => new WriteReply(id, WriteOutcome.ChangedBySomeoneElse),
            429 or >= 500 => new WriteReply(id, WriteOutcome.DatabaseBusy),
            _ => new WriteReply(id, WriteOutcome.Refused, DescribeError(result["error"])),
        });
    }

    private static string DescribeError(JsonNode? error) => error is JsonObject details ? $"{details["type"]}: {details["reason"]}" : "no reason given";
}
