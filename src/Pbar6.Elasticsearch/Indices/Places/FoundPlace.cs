namespace Pbar6.Elasticsearch.Indices.Places;

public sealed record FoundPlace(PlaceForNewRecords? Place, string? Problem = null);
