using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class UndoCommand(RunFinder finder, WorkerStopper stopper, AssembledScript assembled, TaskStorage storage, RunWorker worker) : INamedCommand
{
    public static string Name => "undo";

    public static string Description => "Brings back the values from before the newest run. Options: --name";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        await stopper.StopAllWorkers(run, cancellation);
        await storage.Control.StartUndo(run.Id, assembled.Script.Version, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
