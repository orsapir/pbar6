namespace Pbar6.Elasticsearch.Reindexing.Comparing;

public sealed record IndexDifference(string Id, DifferenceKind Kind);
