using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Reindexing;
using Pbar6.Elasticsearch.Reindexing.Following;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Elasticsearch.Schemas.Fields;

namespace Pbar6.Elasticsearch.Targets;

public class ElasticsearchTarget(string name, ElasticsearchIndex index, ITargetValueFormat valueFormat) : IRecordTarget, IWarningSource, IChangingStructure, IRemembersStructure, IInspectableFields
{
    private const int LargestRequestLength = 10_000_000;

    private readonly DocumentReader reader = new(index.Client, index.Family, index.Schemas);
    private readonly ReindexWarnings warnings = new(name, index);
    private readonly MoveFinder moves = new(index);

    public string Name => name;

    public ITargetValueFormat ValueFormat => valueFormat;

    public Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) =>
        reader.ReadByIds(ids, fields, cancellation);

    public Task<IReadOnlyList<string>> FindWarnings(CancellationToken cancellation) => warnings.Find(cancellation);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) =>
        new IndexFieldInspector(index).InspectFields(usage, fields, cancellation);

    public void ForgetStructure() => index.Family.Forget();

    public async Task<StructureState> ReadStructure(CancellationToken cancellation)
    {
        var family = await index.Family.ReadNow(cancellation);
        while (true)
        {
            var runningChange = index.Follower.WritesToNextIndex && family.NextByCurrent.Count > 0 ? $"a reindex from {family.NextByCurrent.First().Key} to {family.NextByCurrent.First().Value} is running" : await moves.FindRunning(family, cancellation);
            var familyAfterwards = runningChange is null ? await index.Family.ReadNow(cancellation) : family;
            if (familyAfterwards.HasSameIndices(family)) return new StructureState(string.Join(',', family.Readable), runningChange);
            family = familyAfterwards;
        }
    }

    public async Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation)
    {
        var skipped = new List<WriteReply>();
        var sent = new List<IndexReply>();
        var family = await index.Family.ReadNow(cancellation);
        var request = new BulkRequest(index.Schemas);
        foreach (var change in changes)
        {
            if (await FindObstacle(request, change, family, cancellation) is { } obstacle) skipped.Add(obstacle);
            if (request.Length < LargestRequestLength) continue;
            sent.AddRange(await Send(request, cancellation));
            request = new BulkRequest(index.Schemas);
        }
        sent.AddRange(await Send(request, cancellation));
        return [.. skipped, .. await ConfirmPlace(sent, cancellation)];
    }

    private async Task<IEnumerable<WriteReply>> ConfirmPlace(IReadOnlyList<IndexReply> replies, CancellationToken cancellation)
    {
        var familyAfterWrite = await index.Family.ReadNow(cancellation);
        foreach (var written in replies.Where(reply => reply.Reply.Outcome == WriteOutcome.Written).GroupBy(reply => reply.Index))
            await index.Follower.AfterWrite(written.Key, written.Select(reply => reply.Reply.Id).ToList(), familyAfterWrite, cancellation);
        return replies.Select(reply => reply.Reply.Outcome == WriteOutcome.Written && !familyAfterWrite.Readable.Contains(reply.Index)
            ? new WriteReply(reply.Reply.Id, WriteOutcome.ChangedBySomeoneElse)
            : reply.Reply);
    }

    private async Task<WriteReply?> FindObstacle(BulkRequest request, RecordChange change, IndexFamily family, CancellationToken cancellation)
    {
        if (change.Kind != ChangeKind.Add) return await TryAddToRequest(request, change, family, cancellation) ? null : new WriteReply(change.Id, WriteOutcome.ChangedBySomeoneElse);
        var found = await index.Places.Find(change.NewValues, family, cancellation);
        if (found.Place is null) return new WriteReply(change.Id, WriteOutcome.Refused, found.Problem);
        request.Add(change.Id, change.NewValues, found.Place);
        return null;
    }

    private async Task<bool> TryAddToRequest(BulkRequest request, RecordChange change, IndexFamily family, CancellationToken cancellation)
    {
        if (!family.Readable.Contains(((IndexPosition)change.Seen!.ChangeMarker).Index)) return false;
        if (change.Kind == ChangeKind.Remove) request.Remove(change.Seen);
        else if (change.FieldsToDrop.Count > 0) return await TryAddReplacement(request, change, cancellation);
        else request.Update(change);
        return true;
    }

    private async Task<bool> TryAddReplacement(BulkRequest request, RecordChange change, CancellationToken cancellation)
    {
        var current = (await ReadByIds([change.Id], FieldSelection.WholeRecord, cancellation)).GetValueOrDefault(change.Id);
        if (current is null || !current.ChangeMarker.Equals(change.Seen!.ChangeMarker)) return false;
        var wholeRecord = (JsonObject)current.Fields.DeepClone();
        foreach (var fieldName in change.FieldsToDrop) wholeRecord.Remove(fieldName);
        foreach (var (fieldName, value) in change.NewValues) wholeRecord[fieldName] = value?.DeepClone();
        request.Replace(current, wholeRecord);
        return true;
    }

    private async Task<IEnumerable<IndexReply>> Send(BulkRequest request, CancellationToken cancellation) =>
        request.Length == 0 ? [] : BulkResponse.ReadReplies(await index.Client.PostBulk(request.Body, cancellation));
}
