using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunReports(SqlDatabase database, IRunRepository runs) : IRunReports
{
    private const int MostItemsShown = 1_000;

    public async Task<RunReport> Create(long runId, CancellationToken cancellation)
    {
        var run = await runs.Get(runId, cancellation);
        return await database.Query(async session =>
        {
            SqlArgument id = ("run_id", runId);
            SqlArgument open = ("open", nameof(AttentionState.Open));
            var items = new List<AttentionItem>();
            await session.ReadWhile(
                "select RECORD_ID, REASON, ITEM_STATE, ACCEPTED_BY, REMARK from PBAR6_ATTENTION where RUN_ID = :run_id order by RECORD_ID",
                row => { items.Add(ReadItem(row)); return items.Count < MostItemsShown; }, id);
            return new RunReport(
                run,
                await ReadCounts(session, id),
                await session.ReadNumber("select count(*) from PBAR6_CHUNK where RUN_ID = :run_id", id),
                await session.ReadNumber("select count(*) from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id", id),
                await session.ReadNumber("select count(*) from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE = :open", id, open),
                items,
                (int)await session.ReadNumber("select count(*) from PBAR6_WORKER where RUN_ID = :run_id", id));
        }, cancellation);
    }

    private static async Task<Dictionary<RunPhase, RecordCounts>> ReadCounts(SqlSession session, SqlArgument runId)
    {
        var counts = new Dictionary<RunPhase, RecordCounts>();
        foreach (var table in (string[])["PBAR6_CHUNK", "PBAR6_FINISHED_CHUNK"])
        {
            var rows = await session.Read($"select PHASE, {CountColumns.Sums} from {table} where RUN_ID = :run_id group by PHASE", row => (Phase: (RunPhase)row.Number(0), Counts: CountColumns.Read(row, 1)), runId);
            foreach (var row in rows) counts[row.Phase] = counts.GetValueOrDefault(row.Phase, RecordCounts.None) + row.Counts;
        }
        return counts;
    }

    private static AttentionItem ReadItem(SqlRow row) => new(row.Text(0), row.Text(1), Enum.Parse<AttentionState>(row.Text(2)), row.TextOrNull(3), row.TextOrNull(4));
}
