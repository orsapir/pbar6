namespace Pbar6.Elasticsearch.Indices;

public sealed record IndexFamily(IReadOnlyList<string> Readable, IReadOnlyDictionary<string, string> NextByCurrent, IReadOnlyList<string> Replaced, IReadOnlyList<string> Others);
