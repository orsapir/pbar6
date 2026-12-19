namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed record ComparisonResult(long Documents, IReadOnlyList<IndexDifference> Differences)
{
    public bool AreEqual => Differences.Count == 0;
}
