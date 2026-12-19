namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed record RepairResult(long Documents, long Repaired, bool AreEqual);
