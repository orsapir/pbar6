using Pbar6.Core.Histories;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlHistoryRepository(SqlDatabase database) : IHistoryRepository
{
    private const string AddedByRun = "added";
    private const string ChangedByRun = "changed";

    public Task<IReadOnlyList<RecordHistory>> ReadByIds(long runId, IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<RecordHistory>>(async session =>
    {
        var histories = new List<RecordHistory>();
        foreach (var target in await MemoryShelf.ListPlaces(session, MemoryKind.OldValues, runId))
            histories.AddRange((await new MemoryShelf(session, MemoryKind.OldValues, target, runId).Find(ids)).Select(row => Describe(target, row.Item, row.State, row.Body!)));
        return histories;
    }, cancellation);

    public Task<IReadOnlyList<RecordHistory>> ReadPage(long runId, HistoryPosition? after, bool onlyAddedRecords, int count, CancellationToken cancellation) => database.Query<IReadOnlyList<RecordHistory>>(async session =>
    {
        var sql = $"select PLACE, ITEM, STATE, BODY from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind";
        var arguments = new List<SqlArgument> { ("run_id", runId), ("kind", MemoryKind.OldValues) };
        if (onlyAddedRecords)
        {
            sql += " and STATE = :added";
            arguments.Add(("added", AddedByRun));
        }
        if (after is not null)
        {
            sql += " and (PLACE > :target or (PLACE = :target and ITEM > :record_id))";
            arguments.AddRange([("target", after.Target), ("record_id", after.Id)]);
        }
        return await session.Read(session.Dialect.LimitRows($"{sql} order by PLACE, ITEM", count), row => Describe(row.Text(0), row.Text(1), row.Text(2), row.Text(3)), [.. arguments]);
    }, cancellation);

    public Task Save(Chunk chunk, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation) => database.Change(async session =>
    {
        await ChunkFence.UpdateOwnChunk(session, chunk, "STARTS = STARTS");
        foreach (var group in histories.GroupBy(history => history.Target))
            await new MemoryShelf(session, MemoryKind.OldValues, group.Key, chunk.RunId).Replace(group.Select(history => new MemoryRow(history.Id, JsonSerializer.Serialize(history.Fields), history.AddedByRun ? AddedByRun : ChangedByRun)).ToList());
    }, cancellation);

    private static RecordHistory Describe(string target, string id, string? state, string fields) => new(target, id, state == AddedByRun, JsonSerializer.Deserialize<Dictionary<string, FieldHistory>>(fields)!);
}
