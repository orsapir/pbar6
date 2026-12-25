using System.Text.RegularExpressions;
using Pbar6.Core.Problems;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed partial class OpenGroups(Chain chain, HermeticSchema schema, IDifferenceLog log, ChainInspector inspector, CommandArguments arguments)
{
    public async Task<CheckSummary> Read(CancellationToken cancellation)
    {
        await schema.EnsureReady(cancellation);
        return chain.SavesDifferences ? new CheckSummary(chain.Name, 0, await log.ReadOpenGroups(chain.Name, chain.AllowedDelay, cancellation)) : await inspector.InspectNow(cancellation);
    }

    public async Task<string> FindChosen(CancellationToken cancellation)
    {
        var id = arguments.Require("group");
        await schema.EnsureReady(cancellation);
        var isKnown = chain.SavesDifferences ? (await Read(cancellation)).OpenGroups.Any(group => group.Id == id) : GroupName().IsMatch(id);
        return isKnown ? id : throw new UserDecisionNeededException($"There is no open group {id}. Use 'diffs' to see them, or take the group from the log.");
    }

    [GeneratedRegex("^[0-9a-f]{8}$")]
    private static partial Regex GroupName();
}
