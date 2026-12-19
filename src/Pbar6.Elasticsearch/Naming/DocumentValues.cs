namespace Pbar6.Elasticsearch.Naming;

public sealed record DocumentValues(IReadOnlyDictionary<string, string> Fields, IReadOnlyDictionary<string, string> Calculated);
