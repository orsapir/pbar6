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
        await storage.Schema.EnsureCreated(cancellation);
        var run = RunName is { } name ? await storage.Runs.FindByName(name, cancellation) : await storage.Runs.FindNewest(assembled.Script.Name, cancellation);
        return run ?? throw new UserDecisionNeededException("This script has no run yet. Start one with 'run'.");
    }
}
