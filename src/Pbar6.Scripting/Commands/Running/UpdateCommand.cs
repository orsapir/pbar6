using Microsoft.Extensions.Logging;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Scripting.Commands.Running;

public sealed class UpdateCommand(RunFinder finder, WorkerStopper stopper, AssembledScript assembled, TaskStorage storage, RunWorker worker, ILogger<UpdateCommand> logger) : INamedCommand
{
    public static string Name => "update";

    public static string Description => "Brings this version of the script into the newest run and goes on";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        if (!run.KeepsOldValues) logger.LogWarning("{Run} kept no old values. Everything that this version of the script writes becomes right, but what only the earlier version wrote stays as it is", run.Name);
        await stopper.StopAllWorkers(run, cancellation);
        await storage.Control.ChangeVersion(run.Id, assembled.Script.Version, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
