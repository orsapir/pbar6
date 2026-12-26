using Pbar6.Hermetic.Building;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed class DiffsCommand(OpenGroups openGroups, SummaryPrinter printer, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly JsonSerializerOptions Format = new(LinkFactory.CommonFormat) { WriteIndented = true };

    public static string Name => "diffs";

    public static string Description => "Shows the groups of differences. It compares now, so it needs a time range: --from and --until, or --last-hours, or --everything. Only a script that saves its differences shows the last ones without it. Options: --json, --accept-size";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var summary = await openGroups.Read(cancellation);
        if (summary.ComparedNothing || !arguments.Has("json")) printer.Print(summary);
        else output.Show(JsonSerializer.Serialize(summary.OpenGroups, Format));
        return summary.ComparedNothing ? ExitCode.Problem : ExitCode.Success;
    }
}
