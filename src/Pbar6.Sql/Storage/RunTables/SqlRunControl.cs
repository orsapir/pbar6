using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunControl(SqlDatabase database) : IRunControl
{
    private const int IdsPerRetryChunk = 1_000;

    public Task AskWorkersToStop(long runId, CancellationToken cancellation) => database.Change(session =>
        session.Execute($"update {RunRows.Table} set RUN_STATE = :changing where ID = :run_id and RUN_STATE = :running",
            ("changing", nameof(RunState.ChangingVersion)), ("run_id", runId), ("running", nameof(RunState.Running))), cancellation);

    public Task<bool> Continue(long runId, string scriptVersion, CancellationToken cancellation) => database.Change(async session =>
    {
        var canContinue = await session.ReadNumber($"select count(*) from {RunRows.Table} where ID = :run_id and RUN_STATE = :stopped and SCRIPT_VERSION = :script_version",
            ("run_id", runId), ("stopped", nameof(RunState.Stopped)), ("script_version", scriptVersion)) == 1;
        if (canContinue) await Resume(session, runId, (RunPhase)await session.ReadNumber($"select PHASE from {RunRows.Table} where ID = :run_id", ("run_id", runId)), scriptVersion);
        return canContinue;
    }, cancellation);

    public Task ChangeVersion(long runId, string scriptVersion, CancellationToken cancellation) => database.Change(async session =>
    {
        var workRanges = await ReadWorkRanges(session, runId);
        await DeleteAllChunks(session, runId);
        await Resume(session, runId, RunPhase.Work, scriptVersion);
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Work, workRanges);
    }, cancellation);

    public Task StartUndo(long runId, string scriptVersion, CancellationToken cancellation) => database.Change(async session =>
    {
        var canBeUndone = await session.ReadNumber($"select count(*) from {RunRows.Table} where ID = :run_id and RUN_STATE <> :forgotten and KEEPS_OLD_VALUES = 1", ("run_id", runId), ("forgotten", nameof(RunState.Forgotten))) > 0;
        if (!canBeUndone) throw new UserDecisionNeededException("This run has no old values, so it can't be undone. It kept none, or they were deleted with 'forget'.");
        await session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen}", ("run_id", runId));
        await Resume(session, runId, RunPhase.Undo, scriptVersion);
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Undo, [KeyRange.Everything]);
    }, cancellation);

    public Task<int> RetryOpenRecords(long runId, CancellationToken cancellation) => database.Change(async session =>
    {
        var openIds = await session.Read($"select ITEM from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind and STATE = :open order by ITEM", row => row.Text(0), ("run_id", runId), ("kind", MemoryKind.Attention), ("open", nameof(AttentionState.Open)));
        if (openIds.Count == 0) return 0;
        var version = (await session.Read($"select SCRIPT_VERSION from {RunRows.Table} where ID = :run_id", row => row.Text(0), ("run_id", runId))).Single();
        await session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen} and PHASE <> :work", ("run_id", runId), ("work", (int)RunPhase.Work));
        await Resume(session, runId, RunPhase.Work, version);
        await ChunkInserter.InsertIdLists(session, runId, openIds.Chunk(IdsPerRetryChunk).ToList());
        return openIds.Count;
    }, cancellation);

    public Task<int> AcceptOpenRecords(long runId, string acceptedBy, string comment, CancellationToken cancellation) => database.Change(async session =>
    {
        var accepted = await session.Execute(
            $"update {MemoryTable.Name} set STATE = :accepted, REMARK = :remark where RUN_ID = :run_id and KIND = :kind and STATE = :open",
            ("accepted", nameof(AttentionState.Accepted)), ("remark", new Acceptance(acceptedBy, comment).ToJson()), ("run_id", runId), ("kind", MemoryKind.Attention), ("open", nameof(AttentionState.Open)));
        await session.Execute($"update {RunRows.Table} set RUN_STATE = :passed, REASON = null where ID = :run_id and RUN_STATE = :needs_decision",
            ("passed", nameof(RunState.Passed)), ("run_id", runId), ("needs_decision", nameof(RunState.NeedsDecision)));
        return accepted;
    }, cancellation);

    private static async Task Resume(SqlSession session, long runId, RunPhase phase, string scriptVersion)
    {
        var run = (await session.Read($"{RunRows.Select} where ID = :run_id", RunRows.Read, ("run_id", runId))).Single();
        await ActiveRunRows.LetNobodyElseStart(session, run.ScriptName);
        var others = (await ActiveRunRows.Read(session, run.ScriptName)).Where(other => other.Id != runId).ToList();
        new ActiveRuns(others).EnsureFree(run.Window);
        await session.Execute(
            $"update {RunRows.Table} set PHASE = :phase, RUN_STATE = :running, REASON = null, SCRIPT_VERSION = :script_version, ACTIVE_SCRIPT = :active_script where ID = :run_id",
            ("phase", (int)phase), ("running", nameof(RunState.Running)), ("script_version", scriptVersion), ("active_script", ActiveRunRows.KeyOf(run.ScriptName, run.Window)), ("run_id", runId));
    }

    private static Task<List<KeyRange>> ReadWorkRanges(SqlSession session, long runId) => session.Read(
        $"select AFTER_ID, UP_TO_ID from {TaskTable.Name} where RUN_ID = :run_id and PHASE = :work and ONLY_IDS is null",
        row => new KeyRange(row.TextOrNull(0), row.TextOrNull(1)), ("run_id", runId), ("work", (int)RunPhase.Work));

    private static Task DeleteAllChunks(SqlSession session, long runId) => session.Execute($"delete from {TaskTable.Name} where RUN_ID = :run_id", ("run_id", runId));
}
