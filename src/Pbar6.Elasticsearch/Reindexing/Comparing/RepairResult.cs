namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed record RepairResult(long Documents, long Repaired, IReadOnlyList<string> OnlyInNew, bool IsDone)
{
    public bool AreEqual => IsDone && OnlyInNew.Count == 0;
}
