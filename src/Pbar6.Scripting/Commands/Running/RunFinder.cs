using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunFinder(TaskStorage storage, AssembledScript assembled, CommandArguments arguments)
{
    private const string RunNameOption = "name";

    public string? RunName => arguments.Find(RunNameOption);

    public async Task<RunInfo> Find(CancellationToken cancellation)
    {
        var runs = await FindAll(cancellation);
        return runs.Count == 1 ? runs[0] : throw ActiveRuns.SeveralRuns(runs);
    }

    public async Task<IReadOnlyList<RunInfo>> FindAll(CancellationToken cancellation)
    {
        await storage.Schema.EnsureReady(cancellation);
        if (RunName is { } name) return [await storage.Runs.FindByName(name, cancellation) ?? throw new UserDecisionNeededException($"There is no run with the name {name}.")];
        var newest = await storage.Runs.FindNewest(assembled.Script.Name, cancellation) ?? throw new UserDecisionNeededException("This script has no run yet. Start one with 'run'.");
        return [.. (await storage.Runs.FindActive(assembled.Script.Name, cancellation)).Where(run => run.Id != newest.Id), newest];
    }
}
