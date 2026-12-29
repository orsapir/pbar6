using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Running.Starting;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunCommand(RunStarter starter, FullWay fullWay, RunFinder finder, TimeWindow window, CommandArguments arguments) : INamedCommand
{
    public static string Name => "run";

    public static string Description => "Starts a run on the dates from --from until --until, or helps with the active one. It needs both dates, or --everything for all of time. More options: --name, --new, --first NUMBER for a small run, --full to try, rehearse and do a small run before it, --remote to let the pods in OpenShift do the work, --accept-size for a run that is larger than the setting askAboveRecords";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var request = new RunRequest(finder.RunName, arguments.Has("new"), arguments.FindNumber("first")) { MustHaveDates = true, TakesEverything = arguments.Has(CheckDates.EverythingOption), Window = window, KeepOldValues = arguments.Has(OldValueCost.KeepOption), CostIsAccepted = arguments.Has(OldValueCost.AcceptOption), SizeIsAccepted = arguments.Has(RunSize.AcceptOption), MayDelete = arguments.Has(DeletePermission.Option) };
        return arguments.Has("full") ? await fullWay.Go(request, cancellation) : (await starter.Start(request, cancellation)).ExitCode;
    }
}
