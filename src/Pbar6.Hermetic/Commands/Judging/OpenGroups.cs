using Pbar6.Core.Problems;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Hermetic.Commands.Judging;

public sealed class OpenGroups(Chain chain, HermeticSchema schema, IDifferenceLog log, CommandArguments arguments)
{
    public async Task<IReadOnlyList<DifferenceGroup>> Read(CancellationToken cancellation)
    {
        await schema.EnsureCreated(cancellation);
        return await log.ReadOpenGroups(chain.Name, chain.AllowedDelay, cancellation);
    }

    public async Task<DifferenceGroup> FindChosen(CancellationToken cancellation)
    {
        var id = arguments.Require("group");
        return (await Read(cancellation)).FirstOrDefault(group => group.Id == id) ?? throw new UserDecisionNeededException($"There is no open group {id}. Use 'diffs' to see them.");
    }
}
