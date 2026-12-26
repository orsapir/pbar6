using Pbar6.Hermetic.Alerting;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class CheckCommand(AlertingCheck check) : INamedCommand
{
    public static string Name => "check";

    public static string Description => "Compares all data sources once. It needs a time range: --from and --until, or --last-hours, or --everything. Options: --accept-size for more records than the setting askAboveRecords";

    public async Task<int> Execute(CancellationToken cancellation) => await check.Run(cancellation) is not { } summary ? ExitCode.Problem : summary.IsHermetic ? ExitCode.Success : ExitCode.NeedsDecision;
}
