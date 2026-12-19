namespace Pbar6.Elasticsearch.Naming;

public sealed record DocumentHome(IndexNamePattern Pattern, DateTime? Time, IReadOnlyDictionary<string, string> DocumentValues)
{
    public string NameFor(string? version) => Pattern.CreateName(version ?? "", Time, DocumentValues);
}
