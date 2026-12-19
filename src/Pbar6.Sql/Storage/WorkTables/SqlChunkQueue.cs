using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.WorkTables;

public sealed class SqlChunkQueue(SqlDatabase database) : IChunkQueue
{
    public Task<IReadOnlyList<Chunk>> Claim(RunInfo run, string worker, int count, TimeSpan lease, CancellationToken cancellation) => database.Change<IReadOnlyList<Chunk>>(async session =>
    {
        var chunks = new List<Chunk>();
        await session.ReadWhile(
            $"select CHUNK_NO, AFTER_ID, UP_TO_ID, REACHED_ID, ONLY_IDS, LEASE_NO from PBAR6_CHUNK where RUN_ID = :run_id and PHASE = :phase and LEASE_UNTIL < {session.Dialect.CurrentTimeInMilliseconds} order by CHUNK_NO{session.Dialect.SkipRowsLockedByOthers}",
            row => { chunks.Add(ReadClaimedChunk(run, row)); return chunks.Count < count; },
            ("run_id", run.Id), ("phase", (int)run.Phase));
        await session.ExecuteForEach(
            $"update PBAR6_CHUNK set WORKER = :worker, LEASE_NO = :lease_no, LEASE_UNTIL = {session.Dialect.CurrentTimeInMilliseconds} + :lease where RUN_ID = :run_id and CHUNK_NO = :chunk_no",
            chunks,
            chunk => [("worker", worker), ("lease_no", chunk.LeaseNumber), ("lease", (long)lease.TotalMilliseconds), ("run_id", chunk.RunId), ("chunk_no", chunk.Number)]);
        return chunks;
    }, cancellation);

    public Task<int> ReadStarts(Chunk chunk, CancellationToken cancellation) => database.Query(async session =>
        (int)await session.ReadNumber($"select STARTS from PBAR6_CHUNK where {ChunkFence.Condition}", ChunkFence.Arguments(chunk)), cancellation);

    public Task CountStart(Chunk chunk, CancellationToken cancellation) => database.Change(session => ChunkFence.UpdateOwnChunk(session, chunk, "STARTS = STARTS + 1"), cancellation);

    public Task<bool> SaveProgress(Chunk chunk, StepProgress progress, int attempts, CancellationToken cancellation) => database.Change(async session =>
    {
        await ChunkFence.UpdateOwnChunk(session, chunk, $"REACHED_ID = :reached_id, STARTS = :starts, {CountColumns.Increments}",
            [("reached_id", progress.ReachedId), ("starts", attempts), .. CountColumns.Arguments(progress.Counts)]);
        await AttentionWriter.Save(session, chunk.RunId, progress);
        return await session.ReadNumber("select count(*) from PBAR6_RUN where ID = :run_id and RUN_STATE = :running and SCRIPT_VERSION = :script_version",
            ("run_id", chunk.RunId), ("running", nameof(RunState.Running)), ("script_version", chunk.ScriptVersion)) == 1;
    }, cancellation);

    public Task Complete(Chunk chunk, string worker, CancellationToken cancellation) => database.Change(async session =>
    {
        await ChunkFence.UpdateOwnChunk(session, chunk, "STARTS = 0");
        await session.Execute(
            $"insert into PBAR6_FINISHED_CHUNK (RUN_ID, CHUNK_NO, PHASE, AFTER_ID, UP_TO_ID, ONLY_IDS, WORKER, SCRIPT_VERSION, FINISHED_AT, {CountColumns.List}) select RUN_ID, CHUNK_NO, PHASE, AFTER_ID, UP_TO_ID, ONLY_IDS, :worker, :script_version, {session.Dialect.CurrentTimeInMilliseconds}, {CountColumns.List} from PBAR6_CHUNK where {ChunkFence.Condition}",
            [("worker", worker), ("script_version", chunk.ScriptVersion), .. ChunkFence.Arguments(chunk)]);
        await session.Execute($"delete from PBAR6_CHUNK where {ChunkFence.Condition}", ChunkFence.Arguments(chunk));
    }, cancellation);

    private static Chunk ReadClaimedChunk(RunInfo run, SqlRow row) => new(
        run.Id,
        row.Number(0),
        run.Phase,
        new KeyRange(row.TextOrNull(1), row.TextOrNull(2)),
        row.TextOrNull(3),
        row.TextOrNull(4) is { } ids ? JsonSerializer.Deserialize<string[]>(ids) : null,
        row.Number(5) + 1,
        run.ScriptVersion);
}
