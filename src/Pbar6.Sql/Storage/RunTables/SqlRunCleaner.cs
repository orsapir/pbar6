using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunCleaner(SqlDatabase database) : IRunCleaner
{
    private const int RowsPerDelete = 20_000;

    public async Task<long> ForgetOldValues(long runId, CancellationToken cancellation)
    {
        await MarkAsForgotten(runId, cancellation);
        return await DeleteInParts("PBAR6_HISTORY", "RECORD_ID", runId, cancellation)
            + await DeleteInParts("PBAR6_ANSWER", "QUESTION_KEY", runId, cancellation)
            + await DeleteInParts("PBAR6_SENT", "RECORD_ID", runId, cancellation);
    }

    private Task MarkAsForgotten(long runId, CancellationToken cancellation) => database.Change(async session =>
    {
        var marked = await session.Execute("update PBAR6_RUN set RUN_STATE = :forgotten where ID = :run_id and RUN_STATE in (:passed, :undone, :forgotten_before)",
            ("forgotten", nameof(RunState.Forgotten)), ("run_id", runId), ("passed", nameof(RunState.Passed)), ("undone", nameof(RunState.Undone)), ("forgotten_before", nameof(RunState.Forgotten)));
        if (marked == 0) throw new UserDecisionNeededException("Only a run that passed or was undone can be forgotten.");
    }, cancellation);

    private async Task<long> DeleteInParts(string table, string key, long runId, CancellationToken cancellation)
    {
        var total = 0L;
        while (true)
        {
            var deleted = await database.Change(session => session.Execute(
                $"delete from {table} where RUN_ID = :run_id and {key} in ({session.Dialect.LimitRows($"select {key} from {table} where RUN_ID = :run_id", RowsPerDelete)})",
                ("run_id", runId)), cancellation);
            if (deleted == 0) return total;
            total += deleted;
        }
    }
}
