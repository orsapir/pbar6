using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Checking;

public sealed record CheckSummary(string Chain, int DifferencesSeen, IReadOnlyList<DifferenceGroup> OpenGroups)
{
    public bool IsHermetic => OpenGroups.Count == 0;
}
