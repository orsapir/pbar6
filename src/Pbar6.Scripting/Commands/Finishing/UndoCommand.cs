using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Execution;
using Pbar6.Core.Histories;
using Pbar6.Core.Problems;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class UndoCommand(RunFinder finder, WorkerStopper stopper, AssembledScript assembled, TaskStorage storage, RunWorker worker, ExecutionSettings execution, ILogger<UndoCommand> logger) : INamedCommand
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
        await stopper.StopAllWorkers(run, cancellation);
        await storage.Control.StartUndo(run.Id, assembled.Script.Version, cancellation);
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
