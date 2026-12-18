using Pbar6.Core.Histories;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlHistoryRepository(SqlDatabase database) : IHistoryRepository
{
    private const string SelectHistory = "select TARGET, RECORD_ID, ADDED_BY_RUN, FIELDS from PBAR6_HISTORY where RUN_ID = :run_id";

    public Task<IReadOnlyList<RecordHistory>> ReadByIds(long runId, IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<RecordHistory>>(async session =>
    {
        var histories = new List<RecordHistory>();
        foreach (var target in await ReadTargets(session, runId))
            foreach (var part in SqlIdList.Split(ids))
                histories.AddRange(await session.Read($"{SelectHistory} and TARGET = :target and RECORD_ID in ({SqlIdList.Placeholders(part)})", ReadHistory, [("run_id", runId), ("target", target), .. SqlIdList.Arguments(part)]));
        return histories;
    }, cancellation);

    public Task<IReadOnlyList<RecordHistory>> ReadPage(long runId, HistoryPosition? after, bool onlyAddedRecords, int count, CancellationToken cancellation) => database.Query<IReadOnlyList<RecordHistory>>(async session =>
    {
        var sql = SelectHistory;
        var arguments = new List<SqlArgument> { ("run_id", runId) };
        if (onlyAddedRecords) sql += " and ADDED_BY_RUN = 1";
        if (after is not null)
        {
            sql += " and (TARGET > :target or (TARGET = :target and RECORD_ID > :record_id))";
            arguments.AddRange([("target", after.Target), ("record_id", after.Id)]);
        }
        return await session.Read(session.Dialect.LimitRows($"{sql} order by TARGET, RECORD_ID", count), ReadHistory, [.. arguments]);
    }, cancellation);

    public Task Save(Chunk chunk, IReadOnlyList<RecordHistory> histories, CancellationToken cancellation) => database.Change(async session =>
    {
        await ChunkFence.UpdateOwnChunk(session, chunk, "STARTS = STARTS");
        foreach (var group in histories.GroupBy(history => history.Target))
            foreach (var part in SqlIdList.Split(group.Select(history => history.Id)))
                await session.Execute($"delete from PBAR6_HISTORY where RUN_ID = :run_id and TARGET = :target and RECORD_ID in ({SqlIdList.Placeholders(part)})", [("run_id", chunk.RunId), ("target", group.Key), .. SqlIdList.Arguments(part)]);
        await session.ExecuteForEach(
            "insert into PBAR6_HISTORY (RUN_ID, TARGET, RECORD_ID, ADDED_BY_RUN, FIELDS) values (:run_id, :target, :record_id, :added_by_run, :fields)",
            histories,
            history => [("run_id", chunk.RunId), ("target", history.Target), ("record_id", history.Id), ("added_by_run", history.AddedByRun ? 1 : 0), ("fields", JsonSerializer.Serialize(history.Fields))]);
    }, cancellation);

    private static Task<List<string>> ReadTargets(SqlSession session, long runId) =>
        session.Read("select distinct TARGET from PBAR6_HISTORY where RUN_ID = :run_id", row => row.Text(0), ("run_id", runId));

    private static RecordHistory ReadHistory(SqlRow row) => new(row.Text(0), row.Text(1), row.Number(2) == 1, JsonSerializer.Deserialize<Dictionary<string, FieldHistory>>(row.Text(3))!);
}
