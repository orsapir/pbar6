using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.MadeUp;

public sealed class NotesTarget(SqlDatabase database) : IRecordTarget
{
    private const string Kind = "made-up";
    private const long FirstVersion = 1;
    private const int RowsPerDelete = 1_000;

    public string Name => "notes of pbar";

    public ITargetValueFormat ValueFormat => ElasticsearchValueFormat.Default;

    public Task<IReadOnlyDictionary<string, StoredRecord>> ReadByIds(IReadOnlyCollection<string> ids, FieldSelection fields, CancellationToken cancellation) => database.Query<IReadOnlyDictionary<string, StoredRecord>>(async session =>
        (await new MemoryShelf(session, Kind).Find(ids)).ToDictionary(row => row.Item, row => new StoredRecord(row.Item, ReadFields(row), row.NumberValue!.Value)), cancellation);

    public Task<IReadOnlyList<WriteReply>> WriteUnchanged(IReadOnlyList<RecordChange> changes, CancellationToken cancellation) => database.Change<IReadOnlyList<WriteReply>>(async session =>
    {
        var shelf = new MemoryShelf(session, Kind);
        var known = (await shelf.Find(changes.Select(change => change.Id))).ToDictionary(row => row.Item);
        var replies = new List<WriteReply>();
        foreach (var change in changes) replies.Add(new WriteReply(change.Id, await TryWrite(shelf, change, known.GetValueOrDefault(change.Id)) ? WriteOutcome.Written : WriteOutcome.ChangedBySomeoneElse));
        return replies;
    }, cancellation);

    public Task<long> Count(CancellationToken cancellation) => database.Query(session => session.ReadNumber($"select count(*) from {MemoryTable.Name} where RUN_ID = {MemoryTable.NoRun} and KIND = :kind", ("kind", Kind)), cancellation);

    public async Task DeleteAll(CancellationToken cancellation)
    {
        while (await database.Change(session => new MemoryShelf(session, Kind).DeleteFirst(RowsPerDelete), cancellation) > 0) { }
    }

    private static async Task<bool> TryWrite(MemoryShelf shelf, RecordChange change, MemoryRow? stored)
    {
        if (change.Kind == ChangeKind.Add)
        {
            if (stored is not null) return false;
            await shelf.AddMissing([new MemoryRow(change.Id, change.NewValues.ToJsonString(), NumberValue: FirstVersion)]);
            return true;
        }
        var version = (long)change.Seen!.ChangeMarker;
        if (stored?.NumberValue != version) return false;
        var fields = ReadFields(stored);
        foreach (var name in change.FieldsToDrop) fields.Remove(name);
        foreach (var (name, value) in change.NewValues) fields[name] = value?.DeepClone();
        if (!await shelf.TryMove(change.Id, version, version + 1, fields.ToJsonString())) return false;
        if (change.Kind == ChangeKind.Remove) await shelf.Delete([change.Id]);
        return true;
    }

    private static JsonObject ReadFields(MemoryRow row) => JsonNode.Parse(row.Body!)!.AsObject();
}
