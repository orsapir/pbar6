using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed class ApproveCommand(Chain chain, OpenGroups openGroups, IDifferenceRules rules, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "approve";

    public static string Description => "Turns a proposed verdict into a rule. Options: --group, --by";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var group = await openGroups.FindChosen(cancellation);
        await rules.Approve(chain.Name, group, arguments.Require("by"), cancellation);
        output.Show($"Approved. Group {group.Id} is now a rule.");
        return ExitCode.Success;
    }
}
