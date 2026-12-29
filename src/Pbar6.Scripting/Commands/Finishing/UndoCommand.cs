using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Histories;
using Pbar6.Core.Problems;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class UndoCommand(RunFinder finder, WorkerStopper stopper, AssembledScript assembled, TaskStorage storage, RunWorker worker, ExecutionSettings execution, CommandArguments arguments, ILogger<UndoCommand> logger) : INamedCommand
{
    public static string Name => "undo";

    public static string Description => "Turned off, unless the setting allowUndo of this place says something else. Then it brings back the values from before a run that was started with --keep-old-values. Options: --name";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        OldValueCost.EnsureAllowed(execution.AllowUndo);
        var topics = assembled.Script.Targets.OfType<ISendOnlyTarget>().Select(target => target.Name).ToList();
        if (topics.Count == assembled.Script.Targets.Count) throw new UserDecisionNeededException($"Messages can't be taken back from {string.Join(", ", topics)}. Fix the script, then send the right ones with 'update' or 'run --new'.");
        if (topics.Count > 0) logger.LogWarning("The messages in {Topics} stay. Only the databases are brought back", string.Join(", ", topics));
        var run = await finder.Find(cancellation);
        if (!run.KeepsOldValues) throw OldValueCost.ExplainMissing(run.Name);
        var mayDelete = arguments.Has(DeletePermission.Option);
        if (assembled.Script.MayAddRecords && !mayDelete) throw new UserDecisionNeededException($"This script also adds records, and to undo that means to delete them. pbar never deletes by itself, so nothing was undone. When you want that, type the same command with --{DeletePermission.Option}.");
        await stopper.StopAllWorkers(run, cancellation);
        await storage.Control.StartUndo(run.Id, assembled.Script.Version, mayDelete, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
