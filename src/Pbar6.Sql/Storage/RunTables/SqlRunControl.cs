using System.Data.Common;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunControl(SqlDatabase database) : IRunControl
{
    private const int IdsPerRetryChunk = 1_000;

    public Task AskWorkersToStop(long runId, CancellationToken cancellation) => database.Change(session =>
        session.Execute("update PBAR6_RUN set RUN_STATE = :changing where ID = :run_id and RUN_STATE = :running",
            ("changing", nameof(RunState.ChangingVersion)), ("run_id", runId), ("running", nameof(RunState.Running))), cancellation);

    public Task<bool> Continue(long runId, string scriptVersion, CancellationToken cancellation) => database.Change(async session =>
    {
        var canContinue = await session.ReadNumber("select count(*) from PBAR6_RUN where ID = :run_id and RUN_STATE = :stopped and SCRIPT_VERSION = :script_version",
            ("run_id", runId), ("stopped", nameof(RunState.Stopped)), ("script_version", scriptVersion)) == 1;
        if (canContinue) await Resume(session, runId, (RunPhase)await session.ReadNumber("select PHASE from PBAR6_RUN where ID = :run_id", ("run_id", runId)), scriptVersion);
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
        var isForgotten = await session.ReadNumber("select count(*) from PBAR6_RUN where ID = :run_id and RUN_STATE = :forgotten", ("run_id", runId), ("forgotten", nameof(RunState.Forgotten))) > 0;
        if (isForgotten) throw new UserDecisionNeededException("The old values of this run were deleted with 'forget', so it can't be undone.");
        await session.Execute("delete from PBAR6_CHUNK where RUN_ID = :run_id", ("run_id", runId));
        await Resume(session, runId, RunPhase.Undo, scriptVersion);
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Undo, [KeyRange.Everything]);
    }, cancellation);

    public Task<int> RetryOpenRecords(long runId, CancellationToken cancellation) => database.Change(async session =>
    {
        var openIds = await session.Read("select RECORD_ID from PBAR6_ATTENTION where RUN_ID = :run_id and ITEM_STATE = :open order by RECORD_ID", row => row.Text(0), ("run_id", runId), ("open", nameof(AttentionState.Open)));
        if (openIds.Count == 0) return 0;
        var version = (await session.Read("select SCRIPT_VERSION from PBAR6_RUN where ID = :run_id", row => row.Text(0), ("run_id", runId))).Single();
        await session.Execute("delete from PBAR6_CHUNK where RUN_ID = :run_id and PHASE <> :work", ("run_id", runId), ("work", (int)RunPhase.Work));
        await Resume(session, runId, RunPhase.Work, version);
        await ChunkInserter.InsertIdLists(session, runId, openIds.Chunk(IdsPerRetryChunk).ToList());
        return openIds.Count;
    }, cancellation);

    public Task<int> AcceptOpenRecords(long runId, string acceptedBy, string comment, CancellationToken cancellation) => database.Change(async session =>
    {
        var accepted = await session.Execute(
            "update PBAR6_ATTENTION set ITEM_STATE = :accepted, ACCEPTED_BY = :accepted_by, REMARK = :remark where RUN_ID = :run_id and ITEM_STATE = :open",
            ("accepted", nameof(AttentionState.Accepted)), ("accepted_by", acceptedBy), ("remark", comment), ("run_id", runId), ("open", nameof(AttentionState.Open)));
        await session.Execute("update PBAR6_RUN set RUN_STATE = :passed, REASON = null where ID = :run_id and RUN_STATE = :needs_decision",
            ("passed", nameof(RunState.Passed)), ("run_id", runId), ("needs_decision", nameof(RunState.NeedsDecision)));
        return accepted;
    }, cancellation);

    private static async Task Resume(SqlSession session, long runId, RunPhase phase, string scriptVersion)
    {
        try
        {
            await session.Execute(
                "update PBAR6_RUN set PHASE = :phase, RUN_STATE = :running, REASON = null, SCRIPT_VERSION = :script_version, ACTIVE_SCRIPT = SCRIPT_NAME where ID = :run_id",
                ("phase", (int)phase), ("running", nameof(RunState.Running)), ("script_version", scriptVersion), ("run_id", runId));
        }
        catch (DbException problem) when (session.Dialect.IsUniqueViolation(problem))
        {
            throw new UserDecisionNeededException("Another run of this script is active. Wait until it has ended.");
        }
    }

    private static async Task<List<KeyRange>> ReadWorkRanges(SqlSession session, long runId)
    {
        const string Ranges = "select AFTER_ID, UP_TO_ID from {0} where RUN_ID = :run_id and PHASE = :work and ONLY_IDS is null";
        SqlArgument[] arguments = [("run_id", runId), ("work", (int)RunPhase.Work)];
        static KeyRange ReadRange(SqlRow row) => new(row.TextOrNull(0), row.TextOrNull(1));
        return
        [
            .. await session.Read(string.Format(Ranges, "PBAR6_FINISHED_CHUNK"), ReadRange, arguments),
            .. await session.Read(string.Format(Ranges, "PBAR6_CHUNK"), ReadRange, arguments),
        ];
    }

    private static async Task DeleteAllChunks(SqlSession session, long runId)
    {
        await session.Execute("delete from PBAR6_CHUNK where RUN_ID = :run_id", ("run_id", runId));
        await session.Execute("delete from PBAR6_FINISHED_CHUNK where RUN_ID = :run_id", ("run_id", runId));
    }
}
