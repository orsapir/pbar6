using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Rows;

namespace Pbar6.Sql.Storage.Runs;

public sealed class RunShelf(SqlSession session)
{
    private const string OnlyItem = "-";
    private const string Changed = "changed";
    private const string Unchanged = "unchanged";
    private const int RunsPerPage = 100;
    private const string ThisKind = $"KIND = '{MemoryKind.Run}' and PLACE = '{MemoryTable.NoPlace}' and ITEM = '{OnlyItem}'";

    private readonly MemoryShelf names = new(session, MemoryKind.RunName);
    private readonly MemoryShelf newest = new(session, MemoryKind.NewestRun);

    public async Task<RunInfo?> Find(long id) => (await Find([id])).SingleOrDefault()?.Run;

    public async Task<IReadOnlyList<StartedRun>> Find(IEnumerable<long> ids)
    {
        var runs = new List<StartedRun>();
        foreach (var part in SqlIdList.Split(ids.Cast<object>()))
            runs.AddRange(await session.Read($"select RUN_ID, STATE, BODY, REMARK, NUMBER_VALUE from {MemoryTable.Name} where RUN_ID in ({SqlIdList.Placeholders(part)}) and {ThisKind}", ReadRun, [.. SqlIdList.Arguments(part)]));
        return runs.OrderByDescending(run => run.Run.Id).ToList();
    }

    public async Task<RunInfo?> FindByName(string name) => await names.Find(name) is { } row ? await Find(row.NumberValue!.Value) : null;

    public async Task<IReadOnlyList<StartedRun>> FindNewest(int count)
    {
        var last = (await newest.Find(OnlyItem))?.NumberValue ?? 0;
        return await Find(Enumerable.Range(0, count).Select(index => last - index).Where(id => id > 0));
    }

    public async Task<RunInfo?> FindNewest(string script, Func<RunInfo, bool> isMeant)
    {
        var shelf = new MemoryShelf(session, MemoryKind.RunOfScript, script);
        for (var page = await shelf.ReadLast(RunsPerPage); page.Count > 0; page = await shelf.ReadLast(RunsPerPage, page[^1].Item))
            if ((await Find(page.Select(row => row.NumberValue!.Value))).Select(run => run.Run).FirstOrDefault(isMeant) is { } found) return found;
        return null;
    }

    public async Task<IReadOnlyList<RunInfo>> FindActive(string script) =>
        (await Find((await new MemoryShelf(session, MemoryKind.ActiveRun, script).ReadAll()).Select(row => row.NumberValue!.Value))).Select(run => run.Run).Reverse().ToList();

    public async Task<bool> HasPassed(string script, string version, bool withChanges) =>
        await new MemoryShelf(session, MemoryKind.PassedVersion, script).Find(version) is { } passed && (!withChanges || passed.State == Changed);

    public Task ForgetPassedVersion(RunInfo run) => new MemoryShelf(session, MemoryKind.PassedVersion, run.ScriptName).Delete([run.ScriptVersion]);

    public async Task<long> LetNobodyElseStart()
    {
        if (await newest.Lock(OnlyItem)) return (await newest.Find(OnlyItem))!.NumberValue!.Value;
        var last = Math.Max(await session.ReadNumber($"select max(RUN_ID) from {TaskTable.Name}"), await session.ReadNumber($"select max(RUN_ID) from {MemoryTable.Name}"));
        await newest.Add([new MemoryRow(OnlyItem, NumberValue: last)]);
        return last;
    }

    public async Task Add(RunInfo run)
    {
        await new MemoryShelf(session, MemoryKind.Run, runId: run.Id).Add([new MemoryRow(OnlyItem, SavedRun.Write(run), run.State.ToString(), run.Reason, await session.ReadTime())]);
        await names.Add([new MemoryRow(run.Name, NumberValue: run.Id)]);
        await new MemoryShelf(session, MemoryKind.RunOfScript, run.ScriptName).Add([ToRow(run)]);
        await MarkAsActive(run);
        await newest.TryMove(OnlyItem, run.Id - 1, run.Id);
    }

    public async Task<RunInfo> Open(long id)
    {
        await new MemoryShelf(session, MemoryKind.Run, runId: id).Lock(OnlyItem);
        return await Find(id) ?? throw new UserDecisionNeededException($"There is no run {id}.");
    }

    public async Task Save(RunInfo run)
    {
        await session.Execute($"update {MemoryTable.Name} set STATE = :state, BODY = :body, REMARK = :remark where RUN_ID = :run_id and {ThisKind}",
            ("state", run.State.ToString()), ("body", SavedRun.Write(run)), ("remark", run.Reason), ("run_id", run.Id));
        await MarkAsActive(run);
        if (run.State == RunState.Passed) await RememberPassedVersion(run);
    }

    private async Task MarkAsActive(RunInfo run)
    {
        var shelf = new MemoryShelf(session, MemoryKind.ActiveRun, run.ScriptName);
        if (!run.IsActive) await shelf.Delete([ToRow(run).Item]);
        else if (await shelf.Find(ToRow(run).Item) is null) await shelf.Add([ToRow(run)]);
    }

    private async Task RememberPassedVersion(RunInfo run)
    {
        var versions = new MemoryShelf(session, MemoryKind.PassedVersion, run.ScriptName);
        await versions.AddMissing([new MemoryRow(run.ScriptVersion, State: Unchanged)]);
        if (await session.ReadNumber($"select count(*) from {TaskTable.Name} where RUN_ID = :run_id and WRITTEN_COUNT > 0", ("run_id", run.Id)) > 0) await versions.SetState(run.ScriptVersion, Changed);
    }

    private static MemoryRow ToRow(RunInfo run) => new($"{run.Id:D19}", NumberValue: run.Id);

    private static StartedRun ReadRun(SqlRow row) => new(SavedRun.Read(row.Number(0), row.Text(1), row.Text(2), row.TextOrNull(3)), DateTimeOffset.FromUnixTimeMilliseconds(row.Number(4)));
}
