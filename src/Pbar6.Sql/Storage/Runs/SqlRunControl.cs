using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.Runs;

public sealed class SqlRunControl(SqlDatabase database) : IRunControl
{
    private const int IdsPerRetryChunk = 1_000;

    public Task AskWorkersToStop(long runId, CancellationToken cancellation) => Change(runId, async (_, runs, run) =>
    {
        if (run.State == RunState.Running) await runs.Save(run with { State = RunState.ChangingVersion });
        return true;
    }, cancellation);

    public Task<bool> Continue(long runId, string scriptVersion, CancellationToken cancellation) => Change(runId, async (_, runs, run) =>
    {
        var canContinue = run.State == RunState.Stopped && run.ScriptVersion == scriptVersion;
        if (canContinue) await Resume(runs, run);
        return canContinue;
    }, cancellation);

    public Task ChangeVersion(long runId, string scriptVersion, CancellationToken cancellation) => Change(runId, async (session, runs, run) =>
    {
        var workRanges = await ReadWorkRanges(session, runId);
        await session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id", ("run_id", runId));
        await Resume(runs, run with { Phase = RunPhase.Work, ScriptVersion = scriptVersion });
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Work, workRanges);
        return true;
    }, cancellation);

    public Task StartUndo(long runId, string scriptVersion, bool mayDelete, CancellationToken cancellation) => Change(runId, async (session, runs, run) =>
    {
        if (run.State == RunState.Forgotten || !run.KeepsOldValues) throw new UserDecisionNeededException("This run has no old values, so it can't be undone. It kept none, or they were deleted with 'forget'.");
        await session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen}", ("run_id", runId));
        await runs.ForgetPassedVersion(run);
        await Resume(runs, run with { Phase = RunPhase.Undo, ScriptVersion = scriptVersion, MayDelete = mayDelete });
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Undo, [KeyRange.Everything]);
        return true;
    }, cancellation);

    public Task<int> RetryOpenRecords(long runId, bool mayDelete, CancellationToken cancellation) => Change(runId, async (session, runs, run) =>
    {
        var openIds = await session.Read($"select ITEM from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind and STATE = :open order by ITEM", row => row.Text(0), ("run_id", runId), ("kind", MemoryKind.Attention), ("open", nameof(AttentionState.Open)));
        if (openIds.Count == 0) return 0;
        await session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen} and PHASE <> :work", ("run_id", runId), ("work", (int)RunPhase.Work));
        await Resume(runs, run with { Phase = RunPhase.Work, MayDelete = run.MayDelete || mayDelete });
        await ChunkInserter.InsertIdLists(session, runId, openIds.Chunk(IdsPerRetryChunk).ToList());
        return openIds.Count;
    }, cancellation);

    public Task<int> AcceptOpenRecords(long runId, string acceptedBy, string comment, CancellationToken cancellation) => Change(runId, async (session, runs, run) =>
    {
        var accepted = await session.Execute(
            $"update {MemoryTable.Name} set STATE = :accepted, REMARK = :remark where RUN_ID = :run_id and KIND = :kind and STATE = :open",
            ("accepted", nameof(AttentionState.Accepted)), ("remark", new Acceptance(acceptedBy, comment).ToJson()), ("run_id", runId), ("kind", MemoryKind.Attention), ("open", nameof(AttentionState.Open)));
        if (run.State == RunState.NeedsDecision) await runs.Save(run with { State = RunState.Passed, Reason = null });
        return accepted;
    }, cancellation);

    private Task<T> Change<T>(long runId, Func<SqlSession, RunShelf, RunInfo, Task<T>> change, CancellationToken cancellation) => database.Change(async session =>
    {
        var runs = new RunShelf(session);
        return await change(session, runs, await runs.Open(runId));
    }, cancellation);

    private static async Task Resume(RunShelf runs, RunInfo run)
    {
        await runs.LetNobodyElseStart();
        new ActiveRuns((await runs.FindActive(run.ScriptName)).Where(other => other.Id != run.Id).ToList()).EnsureFree(run.Window);
        await runs.Save(run with { State = RunState.Running, Reason = null });
    }

    private static Task<List<KeyRange>> ReadWorkRanges(SqlSession session, long runId) => session.Read(
        $"select AFTER_ID, UP_TO_ID from {TaskTable.Name} where RUN_ID = :run_id and PHASE = :work and ONLY_IDS is null",
        row => new KeyRange(row.TextOrNull(0), row.TextOrNull(1)), ("run_id", runId), ("work", (int)RunPhase.Work));
}
