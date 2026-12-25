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
        await storage.Schema.EnsureReady(cancellation);
        if (await FindToHelp(request, cancellation) is { IsActive: true }) return;
        request.EnsureHasDates();
        if (!await storage.Runs.HasPassed(assembled.Script.Name, assembled.Script.Version, cancellation))
            throw new UserDecisionNeededException($"This is production, and this version of the script has not passed a small run here. Add '--first 1000' to the same command first, and look at the result. '--{SkipOption}' skips this.");
        if (!await storage.Runs.HasPassedWithChanges(assembled.Script.Name, assembled.Script.Version, cancellation))
            throw new UserDecisionNeededException($"This is production, and the small run of this version changed nothing, so it proved nothing. Do another one that changes some records: with dates where records are wrong, or with a larger '--first'. '--{SkipOption}' skips this.");
    }

    private async Task<RunInfo?> FindToHelp(RunRequest request, CancellationToken cancellation) => request.Name is { } name
        ? await storage.Runs.FindByName(name, cancellation)
        : new ActiveRuns(await storage.Runs.FindActive(assembled.Script.Name, cancellation)).FindToHelp(request.Window);
}
