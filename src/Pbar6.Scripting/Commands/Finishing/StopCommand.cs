using Pbar6.Core.Problems;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class StopCommand(RunFinder finder, TaskStorage storage, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "stop";

    public static string Description => "Stops the active run in all pods. 'continue' goes on at the same place. Options: --name, --by";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        if (!run.IsActive) throw new UserDecisionNeededException($"Run {run.Name} is not active, so there is nothing to stop.");
        await storage.Runs.Stop(run.Id, $"Stopped by {arguments.Find("by") ?? Environment.UserName}. 'continue' goes on at the same place.", cancellation);
        output.Show($"Run {run.Name} was stopped. Every process finishes the batch it is writing, and then ends.");
        return ExitCode.Success;
    }
}
