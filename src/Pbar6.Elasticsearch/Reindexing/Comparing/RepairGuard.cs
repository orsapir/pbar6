using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed class RepairGuard(IndexFamilyReader indices)
{
    public async Task EnsureMayRepair(string oldIndex, string newIndex, CancellationToken cancellation)
    {
        if (await FindObjection(oldIndex, newIndex, cancellation) is { } objection) throw new UserDecisionNeededException($"{newIndex} was not repaired. {objection}");
    }

    public async Task<string?> FindObjection(string oldIndex, string newIndex, CancellationToken cancellation)
    {
        var family = await indices.ReadNow(cancellation);
        if (family.Readable.Contains(newIndex)) return $"{newIndex} is in use already, so the switch has happened, or the two names are in the wrong order. A repair would delete documents that only {newIndex} has.";
        if (!family.Readable.Contains(oldIndex)) return $"{oldIndex} is not in use, so it does not say what is right. In use are: {string.Join(", ", family.Readable)}.";
        if (!indices.Naming.IsKnown || family.NextByCurrent.GetValueOrDefault(oldIndex) == newIndex) return null;
        return family.NextByCurrent.TryGetValue(oldIndex, out var next) ? $"The next version of {oldIndex} is {next}." : $"{oldIndex} has no next version yet.";
    }
}
