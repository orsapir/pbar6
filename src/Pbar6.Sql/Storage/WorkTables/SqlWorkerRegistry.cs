using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;
using Pbar6.Sql.Storage.Runs;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlWorkerRegistry(SqlDatabase database) : IWorkerRegistry
{
    public Task<IReadOnlySet<long>> RenewLeases(long runId, string worker, IReadOnlyCollection<long> heldChunks, TimeSpan lease, CancellationToken cancellation) => database.Change<IReadOnlySet<long>>(async session =>
    {
        SqlArgument[] own = [("run_id", runId), ("worker", worker)];
        var now = session.Dialect.CurrentTimeInMilliseconds;
        SqlArgument[] seen = [.. own, ("kind", MemoryKind.Worker), ("place", MemoryTable.NoPlace)];
        var isKnown = await session.Execute($"update {MemoryTable.Name} set NUMBER_VALUE = {now} where RUN_ID = :run_id and KIND = :kind and PLACE = :place and ITEM = :worker", seen) == 1;
        if (!isKnown) await session.Execute($"insert into {MemoryTable.Name} (RUN_ID, KIND, PLACE, ITEM, NUMBER_VALUE) values (:run_id, :kind, :place, :worker, {now})", seen);
        var renewed = new HashSet<long>();
        foreach (var part in SqlIdList.Split(heldChunks.Cast<object>()))
        {
            var ownHeldChunks = $"RUN_ID = :run_id and {TaskTable.IsOpen} and WORKER = :worker and TASK_NO in ({SqlIdList.Placeholders(part)})";
            SqlArgument[] held = [.. own, .. SqlIdList.Arguments(part)];
            await session.Execute($"update {TaskTable.Name} set LEASE_UNTIL = {now} + :lease where {ownHeldChunks}", [("lease", (long)lease.TotalMilliseconds), .. held]);
            renewed.UnionWith(await session.Read($"select TASK_NO from {TaskTable.Name} where {ownHeldChunks}", row => row.Number(0), held));
        }
        return renewed;
    }, cancellation);

    public Task Leave(long runId, string worker, CancellationToken cancellation) => database.Change(async session =>
    {
        await session.Execute($"update {TaskTable.Name} set WORKER = null, LEASE_UNTIL = 0 where RUN_ID = :run_id and {TaskTable.IsOpen} and WORKER = :worker", ("run_id", runId), ("worker", worker));
        await new MemoryShelf(session, MemoryKind.Worker, runId: runId).Delete([worker]);
    }, cancellation);

    public Task<int> CountSeenWithin(long runId, TimeSpan period, CancellationToken cancellation) => database.Query(session => Count(session, [runId], period), cancellation);

    public Task<int> CountSharingSpeed(long runId, TimeSpan period, CancellationToken cancellation) => database.Query(async session =>
    {
        var runs = new RunShelf(session);
        return await runs.Find(runId) is { } run ? await Count(session, (await runs.FindActive(run.ScriptName)).Select(active => active.Id), period) : 0;
    }, cancellation);

    private static async Task<int> Count(SqlSession session, IEnumerable<long> runIds, TimeSpan period)
    {
        var processes = 0L;
        foreach (var part in SqlIdList.Split(runIds.Cast<object>()))
            processes += await session.ReadNumber(
                $"select count(*) from {MemoryTable.Name} where RUN_ID in ({SqlIdList.Placeholders(part)}) and KIND = :kind and NUMBER_VALUE > {session.Dialect.CurrentTimeInMilliseconds} - :period",
                [.. SqlIdList.Arguments(part), ("kind", MemoryKind.Worker), ("period", (long)period.TotalMilliseconds)]);
        return (int)processes;
    }
}
