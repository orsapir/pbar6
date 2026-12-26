namespace Pbar6.Elasticsearch.Naming;

public sealed class IndexNaming(IReadOnlyList<IndexNameRule> rules)
{
    public static readonly IndexNaming Unknown = new([]);

    public IReadOnlyList<IndexNameRule> Rules => rules;

    public bool IsKnown => rules.Count > 0;

    public IEnumerable<string> Wildcards => rules.Select(rule => rule.Pattern.Wildcard).Distinct();

    public bool DependsOnDocument => rules.Any(rule => rule.IsOnlyForRecent || rule.Pattern.DependsOnDocument);

    public bool Matches(string index) => FindRule(index) is not null;

    public string? FindVersion(string index) => FindRule(index)?.Pattern.FindVersion(index);

    public bool IsNewerVersion(string candidate, string current) =>
        FindRule(current)?.Pattern is { } pattern && pattern.DifferOnlyInVersion(candidate, current) && SchemaVersionOrder.Instance.Compare(pattern.FindVersion(candidate), pattern.FindVersion(current)) > 0;

    public bool MayMove(string from, string to, DateTime now) =>
        FindRule(from) is { IsOnlyForRecent: true } recent && FindRule(to) is { } other && other != recent
        && recent.Pattern.ReadTime(from) is var time && IsNearlyOld(time, recent.FindStart(now)!.Value) && other.Pattern.ReadTime(to).All(part => !time.TryGetValue(part.Key, out var value) || value == part.Value);

    private static bool IsNearlyOld(IReadOnlyDictionary<string, int> time, DateTime start) =>
        !time.TryGetValue("yyyy", out var year) || new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(time.GetValueOrDefault("mm", 1) - 1).AddDays(time.GetValueOrDefault("dd", 1) - 1) < start.AddMonths(1);

    private IndexNameRule? FindRule(string index) => rules.FirstOrDefault(rule => rule.Pattern.Matches(index));
}
