using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Planning;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Rehearsing;
using Pbar6.Core.Scripts;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running.Starting;

namespace Pbar6.Scripting.Commands.Previewing;

public sealed class RehearseCommand(Rehearsal rehearsal, AssembledScript assembled, RehearsalPrinter printer, DeployAdvice advice, ExecutionSettings settings, TimeWindow window, CommandArguments arguments) : INamedCommand
{
    private const int DefaultRecords = 2_000;

    public static string Name => "rehearse";

    public static string Description => "Computes records from everywhere in the source, writes nothing, and shows what would change. Options: --records, --from, --until, --accept-size for a source with more records than the setting askAboveRecords";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        if (!arguments.Has(RunSize.AcceptOption)) await RunSize.EnsureCanLook(assembled.Script.Source, window, settings, cancellation);
        var records = arguments.FindNumber("records") ?? Math.Min(DefaultRecords, assembled.Script.Computation.MostSampleRecords);
        var report = await rehearsal.Rehearse(records, cancellation);
        printer.Print(report);
        advice.ShowBeforeRun(report.TasksOfRun);
        return report.CountOf(Verdict.Failed) == 0 ? ExitCode.Success : ExitCode.NeedsDecision;
    }
}
