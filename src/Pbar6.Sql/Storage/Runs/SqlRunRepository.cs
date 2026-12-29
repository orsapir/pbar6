using System.Data.Common;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.Runs;

public sealed class SqlRunRepository(SqlDatabase database) : IRunRepository
{
    private const int MostAttemptsToGetNumber = 20;

    public Task<RunInfo?> FindByName(string name, CancellationToken cancellation) => Look(runs => runs.FindByName(name), cancellation);

    public Task<RunInfo?> FindNewest(string scriptName, CancellationToken cancellation) => Look(runs => runs.FindNewest(scriptName, _ => true), cancellation);

    public Task<RunInfo?> FindNewest(string scriptName, TimeWindow overlapping, CancellationToken cancellation) => Look(runs => runs.FindNewest(scriptName, run => run.Window.Overlaps(overlapping)), cancellation);

    public Task<IReadOnlyList<RunInfo>> FindActive(string scriptName, CancellationToken cancellation) => Look(runs => runs.FindActive(scriptName), cancellation);

    public Task<bool> HasPassed(string scriptName, string scriptVersion, CancellationToken cancellation) => Look(runs => runs.HasPassed(scriptName, scriptVersion, false), cancellation);

    public Task<bool> HasPassedWithChanges(string scriptName, string scriptVersion, CancellationToken cancellation) => Look(runs => runs.HasPassed(scriptName, scriptVersion, true), cancellation);

    public async Task<RunInfo> Get(long runId, CancellationToken cancellation) =>
        await Look(runs => runs.Find(runId), cancellation) ?? throw new UserDecisionNeededException($"There is no run {runId}.");

    public async Task<RunInfo> CreateOrJoinActive(NewRun run, CancellationToken cancellation)
    {
        for (var attempt = 1; attempt <= MostAttemptsToGetNumber; attempt++)
            if (await TryAddOrFind(run, cancellation) is { } opened) return opened;
        throw new TransientProblemException("Too many runs are starting at the same moment.");
    }

    public Task<bool> TryStartPhase(RunInfo run, RunPhase next, IReadOnlyList<KeyRange> ranges, string? structure, CancellationToken cancellation) => MoveOn(
        run,
        current => current.Structure == run.Structure ? current with { Phase = next, Structure = structure } : null,
        session => ChunkInserter.InsertRanges(session, run.Id, next, ranges),
        cancellation);

    public Task<bool> TryComplete(RunInfo run, RunState finalState, string? reason, CancellationToken cancellation) => MoveOn(
        run, current => current with { State = finalState, Reason = reason }, _ => Task.CompletedTask, cancellation);

    public Task Stop(long runId, string reason, CancellationToken cancellation) => database.Change(async session =>
    {
        var runs = new RunShelf(session);
        if (await runs.Open(runId) is { State: RunState.Running } run) await runs.Save(run with { State = RunState.Stopped, Reason = reason });
    }, cancellation);

    private Task<bool> MoveOn(RunInfo seen, Func<RunInfo, RunInfo?> change, Func<SqlSession, Task> addWork, CancellationToken cancellation) => database.Change(async session =>
    {
        var runs = new RunShelf(session);
        var current = await runs.Open(seen.Id);
        if (current.State != RunState.Running || current.Phase != seen.Phase || await HasOpenChunks(session, seen.Id) || change(current) is not { } changed) return false;
        await runs.Save(changed);
        await addWork(session);
        return true;
    }, cancellation);

    private static async Task<bool> HasOpenChunks(SqlSession session, long runId) => await session.ReadNumber($"select count(*) from {TaskTable.Name} where RUN_ID = :run_id and {TaskTable.IsOpen}", ("run_id", runId)) > 0;

    private async Task<RunInfo?> TryAddOrFind(NewRun wanted, CancellationToken cancellation)
    {
        try
        {
            return await database.Change(async session =>
            {
                var runs = new RunShelf(session);
                var number = await runs.LetNobodyElseStart() + 1;
                if (new ActiveRuns(await runs.FindActive(wanted.ScriptName)).FindSame(wanted.Window) is { } active) return active;
                if (await runs.FindByName(wanted.Name) is { } existing) return existing;
                var run = new RunInfo(number, wanted.Name, wanted.ScriptName, wanted.ScriptVersion, RunPhase.Work, RunState.Running, null, wanted.FormatProfile, wanted.Plan.RecordCount, wanted.Scope, null, wanted.Window, wanted.KeepsOldValues, wanted.MayDelete);
                await runs.Add(run);
                await ChunkInserter.InsertRanges(session, run.Id, run.Phase, wanted.Plan.Ranges);
                return run;
            }, cancellation);
        }
        catch (DbException problem) when (database.Dialect.IsUniqueViolation(problem))
        {
            return null;
        }
    }

    private Task<T> Look<T>(Func<RunShelf, Task<T>> look, CancellationToken cancellation) => database.Query(session => look(new RunShelf(session)), cancellation);
}
