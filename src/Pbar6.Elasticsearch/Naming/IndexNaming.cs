namespace Pbar6.Elasticsearch.Naming;

public sealed class IndexNaming(IReadOnlyList<IndexNameRule> rules)
{
    public static readonly IndexNaming Unknown = new([]);

    public IReadOnlyList<IndexNameRule> Rules => rules;

    public bool IsKnown => rules.Count > 0;

    public IEnumerable<string> Wildcards => rules.Select(rule => rule.Pattern.Wildcard).Distinct();

    public bool DependsOnDocument => rules.Any(rule => rule.LastMonths is not null || rule.Pattern.DocumentFields.Any());

    public bool Matches(string index) => FindPattern(index) is not null;

    public string? FindVersion(string index) => FindPattern(index)?.FindVersion(index);

    public bool IsNewerVersion(string candidate, string current) =>
        FindPattern(current) is { } pattern && pattern.DifferOnlyInVersion(candidate, current) && SchemaVersionOrder.Instance.Compare(pattern.FindVersion(candidate), pattern.FindVersion(current)) > 0;

    private IndexNamePattern? FindPattern(string index) => rules.Select(rule => rule.Pattern).FirstOrDefault(pattern => pattern.Matches(index));
}
