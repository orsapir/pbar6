using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunCleaner(SqlDatabase database) : IRunCleaner
{
    private const int RowsPerDelete = 20_000;

    private static readonly string[] TemporaryKinds = [MemoryKind.OldValues, MemoryKind.Answer];
    private static readonly string[] AllKinds = [.. TemporaryKinds, MemoryKind.Sent];

    public async Task<long> ForgetOldValues(long runId, CancellationToken cancellation)
    {
        await MarkAsForgotten(runId, cancellation);
        return await DeleteKinds(AllKinds, runId, cancellation);
    }

    public Task<long> DeleteTemporaryValues(long runId, CancellationToken cancellation) => DeleteKinds(TemporaryKinds, runId, cancellation);

    private async Task<long> DeleteKinds(IEnumerable<string> kinds, long runId, CancellationToken cancellation)
    {
        var deleted = 0L;
        foreach (var kind in kinds)
            foreach (var place in await database.Query(session => MemoryShelf.ListPlaces(session, kind, runId), cancellation))
                deleted += await DeleteInParts(kind, place, runId, cancellation);
        return deleted;
    }

    private Task MarkAsForgotten(long runId, CancellationToken cancellation) => database.Change(async session =>
    {
        var marked = await session.Execute($"update {RunRows.Table} set RUN_STATE = :forgotten where ID = :run_id and RUN_STATE in (:passed, :undone, :forgotten_before)",
            ("forgotten", nameof(RunState.Forgotten)), ("run_id", runId), ("passed", nameof(RunState.Passed)), ("undone", nameof(RunState.Undone)), ("forgotten_before", nameof(RunState.Forgotten)));
        if (marked == 0) throw new UserDecisionNeededException("Only a run that passed or was undone can be forgotten.");
    }, cancellation);

    private async Task<long> DeleteInParts(string kind, string place, long runId, CancellationToken cancellation)
    {
        var total = 0L;
        while (await database.Change(session => new MemoryShelf(session, kind, place, runId).DeleteFirst(RowsPerDelete), cancellation) is var deleted and > 0) total += deleted;
        return total;
    }
}
