using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlWorkerRegistry(SqlDatabase database) : IWorkerRegistry
{
    public Task<IReadOnlySet<long>> RenewLeases(long runId, string worker, IReadOnlyCollection<long> heldChunks, TimeSpan lease, CancellationToken cancellation) => database.Change<IReadOnlySet<long>>(async session =>
    {
        SqlArgument[] own = [("run_id", runId), ("worker", worker)];
        var now = session.Dialect.CurrentTimeInMilliseconds;
        var isKnown = await session.Execute($"update PBAR6_WORKER set SEEN_AT = {now} where RUN_ID = :run_id and WORKER = :worker", own) == 1;
        if (!isKnown) await session.Execute($"insert into PBAR6_WORKER (RUN_ID, WORKER, SEEN_AT) values (:run_id, :worker, {now})", own);
        var renewed = new HashSet<long>();
        foreach (var part in SqlIdList.Split(heldChunks.Cast<object>()))
        {
            var ownHeldChunks = $"RUN_ID = :run_id and WORKER = :worker and CHUNK_NO in ({SqlIdList.Placeholders(part)})";
            SqlArgument[] held = [.. own, .. SqlIdList.Arguments(part)];
            await session.Execute($"update PBAR6_CHUNK set LEASE_UNTIL = {now} + :lease where {ownHeldChunks}", [("lease", (long)lease.TotalMilliseconds), .. held]);
            renewed.UnionWith(await session.Read($"select CHUNK_NO from PBAR6_CHUNK where {ownHeldChunks}", row => row.Number(0), held));
        }
        return renewed;
    }, cancellation);

    public Task Leave(long runId, string worker, CancellationToken cancellation) => database.Change(async session =>
    {
        SqlArgument[] own = [("run_id", runId), ("worker", worker)];
        await session.Execute("update PBAR6_CHUNK set WORKER = null, LEASE_UNTIL = 0 where RUN_ID = :run_id and WORKER = :worker", own);
        await session.Execute("delete from PBAR6_WORKER where RUN_ID = :run_id and WORKER = :worker", own);
    }, cancellation);

    public Task<int> CountSeenWithin(long runId, TimeSpan period, CancellationToken cancellation) => database.Query(async session =>
        (int)await session.ReadNumber(
            $"select count(*) from PBAR6_WORKER where RUN_ID = :run_id and SEEN_AT > {session.Dialect.CurrentTimeInMilliseconds} - :period",
            ("run_id", runId), ("period", (long)period.TotalMilliseconds)), cancellation);
}
