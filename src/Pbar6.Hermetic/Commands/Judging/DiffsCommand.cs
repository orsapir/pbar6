using Pbar6.Hermetic.Building;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed class DiffsCommand(Chain chain, OpenGroups openGroups, SummaryPrinter printer, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly JsonSerializerOptions Format = new(LinkFactory.CommonFormat) { WriteIndented = true };

    public static string Name => "diffs";

    public static string Description => "Shows the groups of differences. It compares now, unless the script saves its differences. Options: --json";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var groups = await openGroups.Read(cancellation);
        if (arguments.Has("json")) output.Show(JsonSerializer.Serialize(groups, Format));
        else printer.Print(new CheckSummary(chain.Name, 0, groups));
        return ExitCode.Success;
    }
}
