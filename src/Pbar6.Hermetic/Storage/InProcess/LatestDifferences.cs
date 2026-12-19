using Pbar6.Hermetic.Checking;

namespace Pbar6.Hermetic.Storage.InProcess;

public sealed class LatestDifferences(IDifferenceRules rules) : IDifferenceLog
{
    private (DateTimeOffset SeenAt, IReadOnlyList<FoundDifference> Found) latest = (DateTimeOffset.UtcNow, []);

    public Task Record(string chain, IReadOnlyList<FoundDifference> found, CancellationToken cancellation)
    {
        latest = (DateTimeOffset.UtcNow, found);
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<DifferenceGroup>> ReadOpenGroups(string chain, TimeSpan allowedDelay, CancellationToken cancellation)
    {
        var known = await rules.Read(chain, cancellation);
        return latest.Found
            .GroupBy(difference => GroupId.Create(difference.Step, difference.Field, difference.Pattern))
            .Where(group => known.GetValueOrDefault(group.Key)?.HidesDifferences != true)
            .OrderByDescending(group => group.Count())
            .Select(group => Describe(group.Key, group.MinBy(difference => difference.RecordId, StringComparer.Ordinal)!, group.Count(), known.GetValueOrDefault(group.Key)))
            .ToList();
    }

    private DifferenceGroup Describe(string id, FoundDifference example, int records, DifferenceRule? rule) =>
        new(id, example.Step, example.Field, example.Pattern, records, latest.SeenAt, example.RecordId, example.Left, example.Right, rule?.Verdict, rule?.Reason);
}
