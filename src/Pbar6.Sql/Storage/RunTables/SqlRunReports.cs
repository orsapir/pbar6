using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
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
            SqlArgument attention = ("kind", MemoryKind.Attention);
            SqlArgument open = ("open", nameof(AttentionState.Open));
            var items = new List<AttentionItem>();
            await session.ReadWhile(
                $"select ITEM, BODY, STATE, REMARK from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind order by ITEM",
                row => { items.Add(ReadItem(row)); return items.Count < MostItemsShown; }, id, attention);
            return new RunReport(
                run,
                await ReadCounts(session, id),
                await session.ReadNumber($"select count(*) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen}", id),
                await session.ReadNumber($"select count(*) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsFinished}", id),
                await session.ReadNumber($"select count(*) from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind and STATE = :open", id, attention, open),
                items,
                (int)await session.ReadNumber($"select count(*) from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind", id, ("kind", MemoryKind.Worker)));
        }, cancellation);
    }

    private static async Task<Dictionary<RunPhase, RecordCounts>> ReadCounts(SqlSession session, SqlArgument runId) =>
        (await session.Read($"select PHASE, {CountColumns.Sums} from {TaskTable.Name} where RUN_ID = :run_id group by PHASE", row => (Phase: (RunPhase)row.Number(0), Counts: CountColumns.Read(row, 1)), runId)).ToDictionary(row => row.Phase, row => row.Counts);

    private static AttentionItem ReadItem(SqlRow row)
    {
        var acceptance = Acceptance.FromJson(row.TextOrNull(3));
        return new AttentionItem(row.Text(0), row.Text(1), Enum.Parse<AttentionState>(row.Text(2)), acceptance?.By, acceptance?.Comment);
    }
}
