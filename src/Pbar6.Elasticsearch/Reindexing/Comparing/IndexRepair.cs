using Pbar6.Elasticsearch.Reindexing.Following;

namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed class IndexRepair(IndexComparison comparison, CurrentDocumentCopier copier, RepairGuard guard)
{
    private const int MostPasses = 10;
    private const int DocumentsPerPart = 1_000;

    public async Task<RepairResult> Repair(string oldIndex, string newIndex, bool mayDelete, CancellationToken cancellation)
    {
        await guard.EnsureMayRepair(oldIndex, newIndex, cancellation);
        var repaired = 0L;
        for (var pass = 1; pass <= MostPasses; pass++)
        {
            var result = await comparison.Compare(oldIndex, newIndex, cancellation);
            var repairable = result.Differences.Where(difference => mayDelete || difference.Kind != DifferenceKind.OnlyInNew).Select(difference => difference.Id).ToList();
            if (repairable.Count == 0) return new RepairResult(result.Documents, repaired, result.Differences.Select(difference => difference.Id).ToList(), true);
            foreach (var part in repairable.Chunk(DocumentsPerPart))
            {
                await guard.EnsureMayRepair(oldIndex, newIndex, cancellation);
                await copier.Copy(part, oldIndex, newIndex, mayDelete, cancellation);
                repaired += part.Length;
            }
        }
        return new RepairResult(0, repaired, [], false);
    }
}
