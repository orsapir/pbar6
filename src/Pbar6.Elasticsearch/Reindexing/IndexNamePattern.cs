using System.Text.RegularExpressions;

namespace Pbar6.Elasticsearch.Reindexing;

public sealed partial class IndexNamePattern
{
    private const string VersionPlaceholder = "version";

    private readonly Regex expression;
    private readonly IReadOnlyList<string> placeholders;

    public IndexNamePattern(string pattern)
    {
        placeholders = Placeholder().Matches(pattern).Select(match => match.Groups["name"].Value).Distinct().ToList();
        expression = new Regex("^" + Placeholder().Replace(Regex.Escape(pattern).Replace("\\{", "{"), match => Describe(match.Groups["name"].Value)) + "$");
        Wildcard = Placeholder().Replace(pattern, "*");
        VersionOrder = Comparer<string>.Create((left, right) => CompareVersions(FindVersion(left), FindVersion(right)));
    }

    public string Wildcard { get; }

    public IComparer<string> VersionOrder { get; }

    public bool Matches(string index) => expression.IsMatch(index);

    public string? FindVersion(string index) => placeholders.Contains(VersionPlaceholder) && expression.Match(index) is { Success: true } match ? match.Groups[VersionPlaceholder].Value : null;

    public bool IsNewerVersion(string candidate, string current) => HaveSamePeriod(candidate, current) && VersionOrder.Compare(candidate, current) > 0;

    private bool HaveSamePeriod(string left, string right)
    {
        var (leftMatch, rightMatch) = (expression.Match(left), expression.Match(right));
        return leftMatch.Success && rightMatch.Success
            && placeholders.Where(name => name != VersionPlaceholder).All(name => leftMatch.Groups[name].Value == rightMatch.Groups[name].Value);
    }

    private static int CompareVersions(string? left, string? right) =>
        ReadNumbers(left).Zip(ReadNumbers(right), (a, b) => a.CompareTo(b)).FirstOrDefault(order => order != 0) is var byNumber and not 0 ? byNumber : string.CompareOrdinal(left, right);

    private static IEnumerable<long> ReadNumbers(string? version) => Digits().Matches(version ?? "").Select(match => long.Parse(match.Value));

    private static string Describe(string placeholder) => placeholder switch
    {
        "yyyy" => @"(?<yyyy>\d{4})",
        "mm" or "dd" => $@"(?<{placeholder}>\d{{2}})",
        "quarter" => "(?<quarter>[1-4])",
        _ => $"(?<{placeholder}>[a-z0-9.]+)",
    };

    [GeneratedRegex(@"\{(?<name>[a-z]+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
