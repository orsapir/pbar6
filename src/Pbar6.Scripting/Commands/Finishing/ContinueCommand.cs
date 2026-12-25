using Pbar6.Core.Problems;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class ContinueCommand(RunFinder finder, AssembledScript assembled, TaskStorage storage, RunWorker worker) : INamedCommand
{
    public static string Name => "continue";

    public static string Description => "Goes on with a stopped run at the same place. Options: --name";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        if (!await storage.Control.Continue(run.Id, assembled.Script.Version, cancellation))
            throw new UserDecisionNeededException($"Run {run.Name} can't continue. Only a stopped run can, and only with the same script. After a change of the script, use 'update'.");
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
