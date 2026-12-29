using Pbar6.Core.Problems;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class ForgetCommand(RunFinder finder, TaskStorage storage, ICommandOutput output) : INamedCommand
{
    public static string Name => "forget";

    public static string Description => "Deletes the saved old values of a finished run. It can't be undone after that. Options: --name (needed)";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public static bool ChangesOnlyOwnTables(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        if (finder.RunName is null) throw new UserDecisionNeededException("Name the run, so the wrong one is not forgotten: forget --name RUN");
        await storage.Schema.EnsureReady(cancellation);
        var run = await finder.Find(cancellation);
        var deleted = await storage.Cleaner.ForgetOldValues(run.Id, cancellation);
        output.Show($"Deleted {deleted:N0} saved values of {run.Name}. This run can't be undone any more.");
        return ExitCode.Success;
    }
}
