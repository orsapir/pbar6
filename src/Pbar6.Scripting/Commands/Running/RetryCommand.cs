using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RetryCommand(RunFinder finder, AssembledScript assembled, TaskStorage storage, RunWorker worker, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "retry";

    public static string Description => $"Does the records again that need a decision. --{DeletePermission.Option} also deletes those that only this run added and that are gone at the source";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        if (run.IsActive) throw new UserDecisionNeededException($"Run {run.Name} is still working. Wait until it has ended.");
        if (run.ScriptVersion != assembled.Script.Version) throw new UserDecisionNeededException("The script has changed since this run. Use 'update', so that all records get the same version.");
        output.Show($"{await storage.Control.RetryOpenRecords(run.Id, arguments.Has(DeletePermission.Option), cancellation):N0} records are done again.");
        return await worker.WorkAndReport(run.Id, cancellation);
    }
}
