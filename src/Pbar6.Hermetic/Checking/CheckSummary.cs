using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Checking;

public sealed record CheckSummary(string Chain, int DifferencesSeen, IReadOnlyList<DifferenceGroup> OpenGroups)
{
    public IReadOnlyList<ListedRecords> Listed { get; init; } = [];

    public bool ComparedNothing => Listed.Count > 0 && Listed.All(source => source.Count == 0);

    public bool IsHermetic => OpenGroups.Count == 0 && !ComparedNothing;
}
