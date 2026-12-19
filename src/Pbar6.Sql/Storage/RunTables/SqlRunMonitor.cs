using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunMonitor(SqlDatabase database) : IRunMonitor
{
    private const int MillisecondsPerSecond = 1_000;
    private const int ChunksPerPoint = 3;

    public Task<IReadOnlyList<StartedRun>> ListNewest(int count, CancellationToken cancellation) => Query<IReadOnlyList<StartedRun>>([], async session =>
        await session.Read(session.Dialect.LimitRows($"{RunRows.Select} order by ID desc", count), ReadRun), cancellation);

    public Task<StartedRun?> Find(long runId, CancellationToken cancellation) => Query<StartedRun?>(null, async session =>
        (await session.Read($"{RunRows.Select} where ID = :run_id", ReadRun, ("run_id", runId))).SingleOrDefault(), cancellation);

    public Task<IReadOnlyList<RunOverview>> Describe(IReadOnlyList<StartedRun> runs, TimeSpan seenWithin, CancellationToken cancellation) =>
        runs.Count == 0 ? Task.FromResult<IReadOnlyList<RunOverview>>([]) : Query<IReadOnlyList<RunOverview>>([], session => Describe(session, runs, seenWithin), cancellation);

    public Task<IReadOnlyList<SeenWorker>> ListWorkers(long runId, CancellationToken cancellation) => Query<IReadOnlyList<SeenWorker>>([], async session => await session.Read($"""
        select seen.ITEM, {session.Dialect.CurrentTimeInMilliseconds} - seen.NUMBER_VALUE, (select count(*) from {TaskTable.Name} task where task.RUN_ID = seen.RUN_ID and task.{TaskTable.IsOpen} and task.WORKER = seen.ITEM)
        from {MemoryTable.Name} seen
        where seen.RUN_ID = :run_id and seen.KIND = :kind
        order by seen.ITEM
        """.ReplaceLineEndings("\n"), row => new SeenWorker(row.Text(0), (int)Math.Max(0, row.Number(1) / MillisecondsPerSecond), row.Number(2)), ("run_id", runId), ("kind", MemoryKind.Worker)), cancellation);

    public Task<SpeedHistory> ReadSpeed(long runId, int mostPoints, CancellationToken cancellation) => Query(SpeedHistory.Empty, async session =>
    {
        SqlArgument run = ("run_id", runId);
        var borders = (await session.Read($"select CREATED_AT, coalesce((select max(FINISHED_AT) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsFinished}), CREATED_AT) from {RunRows.Table} where ID = :run_id", row => (Start: row.Number(0), End: row.Number(1)), run)).SingleOrDefault();
        var finishedChunks = await session.ReadNumber($"select count(*) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsFinished}", run);
        var usefulPoints = Math.Clamp(finishedChunks / ChunksPerPoint, 1, mostPoints);
        var width = (int)Math.Max(MillisecondsPerSecond, Math.Ceiling((borders.End - borders.Start + 1) / (double)usefulPoints / MillisecondsPerSecond) * MillisecondsPerSecond);
        var from = $"FINISHED_AT - {session.Dialect.Remainder($"(FINISHED_AT - {borders.Start})", width)}";
        var points = await session.Read($"select {from}, PHASE, sum(READ_COUNT) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsFinished} and FINISHED_AT >= {borders.Start} group by {from}, PHASE order by 1, 2", row => new SpeedPoint(ToTime(row.Number(0)), (RunPhase)row.Number(1), row.Number(2)), run);
        return new SpeedHistory(width / MillisecondsPerSecond, points);
    }, cancellation);

    private Task<T> Query<T>(T answerWithoutTables, Func<SqlSession, Task<T>> work, CancellationToken cancellation) => database.Query(async session =>
        (await session.Read(session.Dialect.SelectTableNames, row => row.Text(0))).Contains(RunRows.Table) ? await work(session) : answerWithoutTables, cancellation);

    private static async Task<IReadOnlyList<RunOverview>> Describe(SqlSession session, IReadOnlyList<StartedRun> runs, TimeSpan seenWithin)
    {
        var ids = runs.Select(run => (object)run.Run.Id).ToArray();
        var ofRuns = $"RUN_ID in ({SqlIdList.Placeholders(ids)})";
        var arguments = SqlIdList.Arguments(ids).ToArray();
        var counts = await session.Read($"select RUN_ID, PHASE, {CountColumns.Sums} from {TaskTable.Name} where {ofRuns} group by RUN_ID, PHASE", row => (RunId: row.Number(0), Phase: (RunPhase)row.Number(1), Counts: CountColumns.Read(row, 2)), arguments);
        var lastChunks = await ReadNumbers(session, $"select RUN_ID, max(FINISHED_AT) from {TaskTable.Name} where {ofRuns} and {TaskTable.IsFinished} group by RUN_ID", arguments);
        var openItems = await ReadNumbers(session, $"select RUN_ID, count(*) from {MemoryTable.Name} where {ofRuns} and KIND = '{MemoryKind.Attention}' and STATE = '{nameof(AttentionState.Open)}' group by RUN_ID", arguments);
        var processes = await ReadNumbers(session, $"select RUN_ID, count(*) from {MemoryTable.Name} where {ofRuns} and KIND = '{MemoryKind.Worker}' and NUMBER_VALUE > {session.Dialect.CurrentTimeInMilliseconds} - {(long)seenWithin.TotalMilliseconds} group by RUN_ID", arguments);
        var countsByRun = counts.ToLookup(entry => entry.RunId);
        return runs.Select(run => new RunOverview(
            run.Run,
            run.StartedAt,
            lastChunks.TryGetValue(run.Run.Id, out var last) ? ToTime(last) : null,
            countsByRun[run.Run.Id].ToDictionary(entry => entry.Phase, entry => entry.Counts),
            openItems.GetValueOrDefault(run.Run.Id),
            (int)processes.GetValueOrDefault(run.Run.Id))).ToList();
    }

    private static async Task<Dictionary<long, long>> ReadNumbers(SqlSession session, string sql, SqlArgument[] arguments) =>
        (await session.Read(sql, row => (RunId: row.Number(0), Number: row.Number(1)), arguments)).ToDictionary(row => row.RunId, row => row.Number);

    private static StartedRun ReadRun(SqlRow row) => new(RunRows.Read(row), ToTime(row.Number(RunRows.CreatedAtColumn)));

    private static DateTimeOffset ToTime(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
}
