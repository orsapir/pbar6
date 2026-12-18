using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Scripting.Commands.Running;

public sealed class UpdateCommand(RunFinder finder, WorkerStopper stopper, AssembledScript assembled, TaskStorage storage, RunWorker worker) : INamedCommand
{
    public static string Name => "update";

    public static string Description => "Brings this version of the script into the newest run and goes on";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        await stopper.StopAllWorkers(run, cancellation);
        await storage.Control.ChangeVersion(run.Id, assembled.Script.Version, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
