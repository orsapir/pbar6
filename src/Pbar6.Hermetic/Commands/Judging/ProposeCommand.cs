using Pbar6.Core.Problems;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed class ProposeCommand(Chain chain, OpenGroups openGroups, IDifferenceRules rules, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private static readonly string[] Verdicts = ["harmless", "bad", "unsure"];

    public static string Name => "propose";

    public static string Description => "Saves a verdict for a person to approve. Options: --group, --verdict harmless|bad|unsure, --reason";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var verdict = arguments.Require("verdict");
        if (!Verdicts.Contains(verdict)) throw new UserDecisionNeededException($"The verdict must be one of: {string.Join(", ", Verdicts)}.");
        var group = await openGroups.FindChosen(cancellation);
        await rules.Propose(chain.Name, group, verdict, arguments.Require("reason"), cancellation);
        output.Show($"Proposed '{verdict}' for group {group.Id}. A person approves it with 'approve --group {group.Id} --by NAME'.");
        return ExitCode.Success;
    }
}
