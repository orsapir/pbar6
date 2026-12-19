namespace Pbar6.Elasticsearch.Naming;

public sealed record DocumentHome(IndexNamePattern Pattern, DateTime? Time, DocumentValues Values)
{
    public string NameFor(string? version) => Pattern.CreateName(version ?? "", Time, Values);
}
