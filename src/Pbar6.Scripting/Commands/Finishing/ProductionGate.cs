using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class ProductionGate(PlatformSettings settings, AssembledScript assembled, TaskStorage storage, CommandArguments arguments)
{
    private const string SkipOption = "without-small-run";

    public async Task EnsureMayStart(RunRequest request, CancellationToken cancellation)
    {
        if (!settings.IsProduction || request.FirstRecords is not null || arguments.Has(SkipOption)) return;
        await storage.Schema.EnsureCreated(cancellation);
        var newest = await storage.Runs.FindNewest(assembled.Script.Name, cancellation);
        var hasPassedSmallRun = newest is { IsWholeSource: false, State: RunState.Passed } && newest.ScriptVersion == assembled.Script.Version;
        if (!hasPassedSmallRun && newest?.IsActive != true)
            throw new UserDecisionNeededException($"This is production, and this version of the script had no small run here. Start with 'run --first 1000' and look at the result. '--{SkipOption}' skips this.");
    }
}
