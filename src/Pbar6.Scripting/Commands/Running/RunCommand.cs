using Pbar6.Core.Execution;
using Pbar6.Core.Histories;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunCommand(ReflowEngine engine, RunFinder finder, ProductionGate gate, RunWorker worker, TimeWindow window, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "run";

    public static string Description => "Starts a run, or helps with the active one. Options: --name, --new, --first NUMBER for a small run, --from and --until for dates, --keep-old-values to be able to undo it, which is expensive";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var request = new RunRequest(finder.RunName, arguments.Has("new"), arguments.FindNumber("first")) { Window = window, KeepOldValues = arguments.Has(OldValueCost.KeepOption), CostIsAccepted = arguments.Has(OldValueCost.AcceptOption) };
        await gate.EnsureMayStart(request, cancellation);
        try
        {
            var run = await engine.OpenOrJoin(request, cancellation);
            return await worker.WorkAndReport(run.Id, cancellation);
        }
        catch (NoRecordsInDatesException nothingToDo)
        {
            output.Show(nothingToDo.Message);
            return ExitCode.Success;
        }
    }
}
