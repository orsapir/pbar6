namespace Pbar6.Elasticsearch.Reindexing;

public sealed record ComparisonResult(long Documents, long Repaired, bool AreEqual);
