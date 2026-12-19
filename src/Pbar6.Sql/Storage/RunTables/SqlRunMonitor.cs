using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunMonitor(SqlDatabase database) : IRunMonitor
{
    private const int MillisecondsPerSecond = 1_000;
    private const int ChunksPerPoint = 3;

    private static readonly string[] ChunkTables = ["PBAR6_CHUNK", "PBAR6_FINISHED_CHUNK"];

    public Task<IReadOnlyList<StartedRun>> ListNewest(int count, CancellationToken cancellation) => Query<IReadOnlyList<StartedRun>>([], async (session, select) =>
        await session.Read(session.Dialect.LimitRows($"{select} order by ID desc", count), ReadRun), cancellation);

    public Task<StartedRun?> Find(long runId, CancellationToken cancellation) => Query<StartedRun?>(null, async (session, select) =>
        (await session.Read($"{select} where ID = :run_id", ReadRun, ("run_id", runId))).SingleOrDefault(), cancellation);

    public Task<IReadOnlyList<RunOverview>> Describe(IReadOnlyList<StartedRun> runs, TimeSpan seenWithin, CancellationToken cancellation) =>
        runs.Count == 0 ? Task.FromResult<IReadOnlyList<RunOverview>>([]) : Query<IReadOnlyList<RunOverview>>([], (session, _) => Describe(session, runs, seenWithin), cancellation);

    public Task<IReadOnlyList<SeenWorker>> ListWorkers(long runId, CancellationToken cancellation) => Query<IReadOnlyList<SeenWorker>>([], async (session, _) => await session.Read($"""
        select w.WORKER, {session.Dialect.CurrentTimeInMilliseconds} - w.SEEN_AT, (select count(*) from PBAR6_CHUNK c where c.RUN_ID = w.RUN_ID and c.WORKER = w.WORKER)
        from PBAR6_WORKER w
        where w.RUN_ID = :run_id
        order by w.WORKER
        """.ReplaceLineEndings("\n"), row => new SeenWorker(row.Text(0), (int)Math.Max(0, row.Number(1) / MillisecondsPerSecond), row.Number(2)), ("run_id", runId)), cancellation);

    public Task<SpeedHistory> ReadSpeed(long runId, int mostPoints, CancellationToken cancellation) => Query(SpeedHistory.Empty, async (session, _) =>
    {
        SqlArgument run = ("run_id", runId);
        var borders = (await session.Read($"select CREATED_AT, coalesce((select max(FINISHED_AT) from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id), CREATED_AT) from {RunRows.RunTable} where ID = :run_id", row => (Start: row.Number(0), End: row.Number(1)), run)).SingleOrDefault();
        var finishedChunks = await session.ReadNumber("select count(*) from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id", run);
        var usefulPoints = Math.Clamp(finishedChunks / ChunksPerPoint, 1, mostPoints);
        var width = (int)Math.Max(MillisecondsPerSecond, Math.Ceiling((borders.End - borders.Start + 1) / (double)usefulPoints / MillisecondsPerSecond) * MillisecondsPerSecond);
        var from = $"FINISHED_AT - {session.Dialect.Remainder($"(FINISHED_AT - {borders.Start})", width)}";
        var points = await session.Read($"select {from}, PHASE, sum(READ_COUNT) from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id and FINISHED_AT >= {borders.Start} group by {from}, PHASE order by 1, 2", row => new SpeedPoint(ToTime(row.Number(0)), (RunPhase)row.Number(1), row.Number(2)), run);
        return new SpeedHistory(width / MillisecondsPerSecond, points);
    }, cancellation);

    private Task<T> Query<T>(T answerWithoutTables, Func<SqlSession, string, Task<T>> work, CancellationToken cancellation) => database.Query(async session =>
    {
        var tables = (await session.Read(session.Dialect.SelectTableNames, row => row.Text(0))).ToHashSet();
        return tables.Contains(RunRows.RunTable) ? await work(session, tables.Contains(RunRows.DatesTable) ? RunRows.Select : RunRows.SelectWithoutDates) : answerWithoutTables;
    }, cancellation);

    private static async Task<IReadOnlyList<RunOverview>> Describe(SqlSession session, IReadOnlyList<StartedRun> runs, TimeSpan seenWithin)
    {
        var ids = runs.Select(run => (object)run.Run.Id).ToArray();
        var ofRuns = $"RUN_ID in ({SqlIdList.Placeholders(ids)})";
        var arguments = SqlIdList.Arguments(ids).ToArray();
        var counts = new List<(long RunId, RunPhase Phase, RecordCounts Counts)>();
        foreach (var table in ChunkTables)
            counts.AddRange(await session.Read($"select RUN_ID, PHASE, {CountColumns.Sums} from {table} where {ofRuns} group by RUN_ID, PHASE", row => (row.Number(0), (RunPhase)row.Number(1), CountColumns.Read(row, 2)), arguments));
        var lastChunks = await ReadNumbers(session, $"select RUN_ID, max(FINISHED_AT) from PBAR6_FINISHED_CHUNK where {ofRuns} group by RUN_ID", arguments);
        var openItems = await ReadNumbers(session, $"select RUN_ID, count(*) from PBAR6_ATTENTION where {ofRuns} and ITEM_STATE = '{nameof(AttentionState.Open)}' group by RUN_ID", arguments);
        var processes = await ReadNumbers(session, $"select RUN_ID, count(*) from PBAR6_WORKER where {ofRuns} and SEEN_AT > {session.Dialect.CurrentTimeInMilliseconds} - {(long)seenWithin.TotalMilliseconds} group by RUN_ID", arguments);
        var countsByRun = counts.ToLookup(entry => entry.RunId);
        return runs.Select(run => new RunOverview(
            run.Run,
            run.StartedAt,
            lastChunks.TryGetValue(run.Run.Id, out var last) ? ToTime(last) : null,
            countsByRun[run.Run.Id].GroupBy(entry => entry.Phase).ToDictionary(group => group.Key, group => group.Aggregate(RecordCounts.None, (sum, entry) => sum + entry.Counts)),
            openItems.GetValueOrDefault(run.Run.Id),
            (int)processes.GetValueOrDefault(run.Run.Id))).ToList();
    }

    private static async Task<Dictionary<long, long>> ReadNumbers(SqlSession session, string sql, SqlArgument[] arguments) =>
        (await session.Read(sql, row => (RunId: row.Number(0), Number: row.Number(1)), arguments)).ToDictionary(row => row.RunId, row => row.Number);

    private static StartedRun ReadRun(SqlRow row) => new(RunRows.Read(row), ToTime(row.Number(RunRows.CreatedAtColumn)));

    private static DateTimeOffset ToTime(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);
}
