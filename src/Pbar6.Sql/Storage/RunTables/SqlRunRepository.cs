using System.Data.Common;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.RunTables;

public sealed class SqlRunRepository(SqlDatabase database) : IRunRepository
{
    private const string SelectRun = RunRows.Select;
    private const int MostAttemptsToGetNumber = 20;
    private const string NoChunkIsWaiting = $"not exists (select 1 from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen})";

    public Task<RunInfo?> FindByName(string name, CancellationToken cancellation) =>
        FindFirst($"{SelectRun} where NAME = :name", ("name", name), cancellation);

    public Task<RunInfo?> FindNewest(string scriptName, CancellationToken cancellation) =>
        FindFirst($"{SelectRun} where SCRIPT_NAME = :script_name order by ID desc", ("script_name", scriptName), cancellation);

    public Task<RunInfo?> FindNewest(string scriptName, TimeWindow overlapping, CancellationToken cancellation) => database.Query(async session =>
    {
        RunInfo? found = null;
        await session.ReadWhile($"{SelectRun} where SCRIPT_NAME = :script_name order by ID desc", row =>
        {
            var run = RunRows.Read(row);
            if (run.Window.Overlaps(overlapping)) found = run;
            return found is null;
        }, ("script_name", scriptName));
        return found;
    }, cancellation);

    public Task<IReadOnlyList<RunInfo>> FindActive(string scriptName, CancellationToken cancellation) =>
        database.Query(session => ActiveRunRows.Read(session, scriptName), cancellation);

    public Task<bool> HasPassed(string scriptName, string scriptVersion, CancellationToken cancellation) => HasPassed(scriptName, scriptVersion, "", cancellation);

    public Task<bool> HasPassedWithChanges(string scriptName, string scriptVersion, CancellationToken cancellation) =>
        HasPassed(scriptName, scriptVersion, $" and exists (select 1 from {TaskTable.Name} where RUN_ID = {RunRows.Table}.ID and WRITTEN_COUNT > 0)", cancellation);

    private Task<bool> HasPassed(string scriptName, string scriptVersion, string condition, CancellationToken cancellation) => database.Query(async session =>
        await session.ReadNumber($"select count(*) from {RunRows.Table} where SCRIPT_NAME = :script_name and SCRIPT_VERSION = :script_version and RUN_STATE in (:passed, :forgotten){condition}",
            ("script_name", scriptName), ("script_version", scriptVersion), ("passed", nameof(RunState.Passed)), ("forgotten", nameof(RunState.Forgotten))) > 0, cancellation);

    public async Task<RunInfo> Get(long runId, CancellationToken cancellation) =>
        await FindFirst($"{SelectRun} where ID = :run_id", ("run_id", runId), cancellation) ?? throw new UserDecisionNeededException($"There is no run {runId}.");

    public async Task<RunInfo> CreateOrJoinActive(NewRun run, CancellationToken cancellation)
    {
        for (var attempt = 1; attempt <= MostAttemptsToGetNumber; attempt++)
        {
            if (await TryInsertOrFindActive(run, cancellation) is { } opened) return opened;
            if (await FindByName(run.Name, cancellation) is { } existing) return existing;
        }
        throw new TransientProblemException("Too many runs are starting at the same moment.");
    }

    public Task<bool> TryStartPhase(RunInfo run, RunPhase next, IReadOnlyList<KeyRange> ranges, string? structure, CancellationToken cancellation) => database.Change(async session =>
    {
        var moved = await session.Execute(
            $"update {RunRows.Table} set PHASE = :next_phase, STRUCTURE = :structure where ID = :run_id and PHASE = :phase and {session.Dialect.EqualsIncludingNull("STRUCTURE", ":old_structure")} and RUN_STATE = :running and {NoChunkIsWaiting}",
            ("next_phase", (int)next), ("structure", structure), ("old_structure", run.Structure), ("run_id", run.Id), ("phase", (int)run.Phase), ("running", nameof(RunState.Running)));
        if (moved == 1) await ChunkInserter.InsertRanges(session, run.Id, next, ranges);
        return moved == 1;
    }, cancellation);

    public Task<bool> TryComplete(RunInfo run, RunState finalState, string? reason, CancellationToken cancellation) => database.Change(async session =>
        await session.Execute(
            $"update {RunRows.Table} set RUN_STATE = :final_state, REASON = :reason, ACTIVE_SCRIPT = null where ID = :run_id and PHASE = :phase and RUN_STATE = :running and {NoChunkIsWaiting}",
            ("final_state", finalState.ToString()), ("reason", reason), ("run_id", run.Id), ("phase", (int)run.Phase), ("running", nameof(RunState.Running))) == 1, cancellation);

    public Task Stop(long runId, string reason, CancellationToken cancellation) => database.Change(session =>
        session.Execute(
            $"update {RunRows.Table} set RUN_STATE = :stopped, REASON = :reason, ACTIVE_SCRIPT = null where ID = :run_id and RUN_STATE = :running",
            ("stopped", nameof(RunState.Stopped)), ("reason", reason), ("run_id", runId), ("running", nameof(RunState.Running))), cancellation);

    private async Task<RunInfo?> TryInsertOrFindActive(NewRun run, CancellationToken cancellation)
    {
        try
        {
            return await database.Change(async session =>
            {
                await ActiveRunRows.LetNobodyElseStart(session, run.ScriptName);
                var runId = await session.ReadNumber($"select max(ID) from {RunRows.Table}") + 1;
                if (new ActiveRuns(await ActiveRunRows.Read(session, run.ScriptName)).FindSame(run.Window) is { } active) return active;
                await Insert(session, runId, run);
                return (await session.Read($"{SelectRun} where ID = :run_id", RunRows.Read, ("run_id", runId))).Single();
            }, cancellation);
        }
        catch (DbException problem) when (database.Dialect.IsUniqueViolation(problem))
        {
            return null;
        }
    }

    private static async Task Insert(SqlSession session, long runId, NewRun run)
    {
        await session.Execute(
            $"insert into {RunRows.Table} (ID, NAME, SCRIPT_NAME, SCRIPT_VERSION, ACTIVE_SCRIPT, PHASE, RUN_STATE, FORMATS, RECORD_COUNT, SCOPE_UP_TO, KEEPS_OLD_VALUES, FROM_TIME, UNTIL_TIME, CREATED_AT) values (:run_id, :name, :script_name, :script_version, :active_script, :phase, :run_state, :formats, :record_count, :scope_up_to, :keeps_old_values, :from_time, :until_time, {session.Dialect.CurrentTimeInMilliseconds})",
            ("run_id", runId), ("name", run.Name), ("script_name", run.ScriptName), ("script_version", run.ScriptVersion), ("active_script", ActiveRunRows.KeyOf(run.ScriptName, run.Window)),
            ("phase", (int)RunPhase.Work), ("run_state", nameof(RunState.Running)), ("formats", run.FormatProfile), ("record_count", run.Plan.RecordCount), ("scope_up_to", run.Scope.UpToId), ("keeps_old_values", run.KeepsOldValues ? 1 : 0),
            ("from_time", run.Window.From?.ToUnixTimeMilliseconds()), ("until_time", run.Window.Until?.ToUnixTimeMilliseconds()));
        await ChunkInserter.InsertRanges(session, runId, RunPhase.Work, run.Plan.Ranges);
    }

    private Task<RunInfo?> FindFirst(string sql, SqlArgument argument, CancellationToken cancellation) => database.Query(async session =>
    {
        RunInfo? found = null;
        await session.ReadWhile(sql, row => { found = RunRows.Read(row); return false; }, argument);
        return found;
    }, cancellation);
}
