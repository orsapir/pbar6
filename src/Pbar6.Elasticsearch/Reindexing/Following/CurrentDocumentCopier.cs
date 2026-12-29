using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Indices.Places;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Reindexing.Following;

public sealed class CurrentDocumentCopier(ElasticsearchClient client, IIndexFinder current, IndexSchemas schemas)
{
    private const int MostRounds = 20;
    private static readonly TimeSpan PauseBetweenRounds = TimeSpan.FromMilliseconds(50);

    public async Task Copy(IReadOnlyCollection<string> ids, string oldIndex, string newIndex, bool mayDelete, CancellationToken cancellation)
    {
        var open = ids.ToHashSet();
        for (var round = 1; open.Count > 0; round++)
        {
            if (round > MostRounds) throw new TransientProblemException($"{newIndex} changed every time {open.Count} documents were about to be copied");
            if (round > 1) await Task.Delay(PauseBetweenRounds, cancellation);
            var inNewIndex = await Read(open, newIndex, cancellation);
            var inOldIndex = await Read(open, oldIndex, cancellation);
            if (inNewIndex.Keys.Any(id => !inOldIndex.ContainsKey(id))) await EnsureIsCurrent(oldIndex, cancellation);
            var request = new BulkRequest(schemas);
            foreach (var id in open.ToList())
                if (!TryAdd(request, newIndex, id, inOldIndex.GetValueOrDefault(id), inNewIndex.GetValueOrDefault(id), mayDelete)) open.Remove(id);
            if (request.Length == 0) return;
            foreach (var (_, reply) in BulkResponse.ReadReplies(await client.PostBulk(request.Body, cancellation)))
            {
                if (reply.Outcome == WriteOutcome.Written) open.Remove(reply.Id);
                if (reply.Outcome == WriteOutcome.Refused) throw new InvalidOperationException($"{newIndex} refused document {reply.Id}: {reply.Reason}");
            }
        }
    }

    private async Task EnsureIsCurrent(string index, CancellationToken cancellation)
    {
        if (!(await current.FindIndicesNow(cancellation)).Contains(index)) throw new TransientProblemException($"{index} was replaced, so it no longer says which documents exist");
    }

    private static bool TryAdd(BulkRequest request, string newIndex, string id, StoredRecord? current, StoredRecord? copy, bool mayDelete)
    {
        if (current is null && (copy is null || !mayDelete)) return false;
        if (current is null) request.Remove(copy!);
        else if (copy is null) request.Add(id, current.Fields, new PlaceForNewRecords(newIndex, newIndex, false));
        else request.Replace(copy, current.Fields);
        return true;
    }

    private Task<IReadOnlyDictionary<string, StoredRecord>> Read(IReadOnlyCollection<string> ids, string index, CancellationToken cancellation) =>
        new DocumentReader(client, new FixedIndices([index]), schemas).ReadByIds(ids, FieldSelection.WholeRecord, cancellation);
}
