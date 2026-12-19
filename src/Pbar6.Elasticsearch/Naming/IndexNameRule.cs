namespace Pbar6.Elasticsearch.Naming;

public sealed record IndexNameRule(IndexNamePattern Pattern, int? LastMonths = null);
