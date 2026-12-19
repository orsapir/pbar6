using Pbar6.Core.Histories;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running.Starting;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunCommand(RunStarter starter, FullWay fullWay, RunFinder finder, TimeWindow window, CommandArguments arguments) : INamedCommand
{
    public static string Name => "run";

    public static string Description => "Starts a run, or helps with the active one. Options: --name, --new, --first NUMBER for a small run, --full to try, rehearse and do a small run before it, --remote to let the pods in OpenShift do the work, --from and --until for dates, --keep-old-values to be able to undo it, which is expensive";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var request = new RunRequest(finder.RunName, arguments.Has("new"), arguments.FindNumber("first")) { Window = window, KeepOldValues = arguments.Has(OldValueCost.KeepOption), CostIsAccepted = arguments.Has(OldValueCost.AcceptOption) };
        return arguments.Has("full") ? await fullWay.Go(request, cancellation) : (await starter.Start(request, cancellation)).ExitCode;
    }
}
