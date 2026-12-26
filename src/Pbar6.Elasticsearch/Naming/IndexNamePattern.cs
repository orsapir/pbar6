using System.Text.RegularExpressions;

namespace Pbar6.Elasticsearch.Naming;

public sealed partial class IndexNamePattern
{
    private const string VersionPlaceholder = "version";
    private const string CalculationMark = "()";

    private static readonly HashSet<string> TimePlaceholders = ["yyyy", "mm", "dd", "quarter"];

    private readonly string pattern;
    private readonly Regex expression;
    private readonly IReadOnlyList<string> placeholders;

    public IndexNamePattern(string pattern)
    {
        this.pattern = pattern;
        var parts = Placeholder().Split(pattern);
        placeholders = parts.Where((_, position) => IsPlaceholder(position)).Distinct().ToList();
        expression = new Regex("^" + string.Concat(parts.Select((part, position) => IsPlaceholder(position) ? Describe(part) : Regex.Escape(part))) + "$");
        Wildcard = Placeholder().Replace(pattern, "*");
    }

    public string Wildcard { get; }

    public bool HasPlaceholders => placeholders.Count > 0;

    public bool HasVersion => placeholders.Contains(VersionPlaceholder);

    public bool NeedsTime => placeholders.Any(TimePlaceholders.Contains);

    public IEnumerable<string> DocumentFields => placeholders.Where(name => name != VersionPlaceholder && !TimePlaceholders.Contains(name) && !IsCalculated(name));

    public IEnumerable<string> CalculatedParts => placeholders.Where(IsCalculated).Select(name => name[..^CalculationMark.Length]);

    public bool DependsOnDocument => DocumentFields.Any() || CalculatedParts.Any();

    public bool Matches(string index) => expression.IsMatch(index);

    public string? FindVersion(string index) => HasVersion && expression.Match(index) is { Success: true } match ? match.Groups[VersionPlaceholder].Value : null;

    public IReadOnlyDictionary<string, int> ReadTime(string index)
    {
        var match = expression.Match(index);
        var parts = placeholders.Where(TimePlaceholders.Contains).ToDictionary(name => name, name => int.Parse(match.Groups[name].Value));
        if (parts.TryGetValue("mm", out var month)) parts["quarter"] = QuarterOf(month);
        return parts;
    }

    public bool DifferOnlyInVersion(string left, string right)
    {
        var (leftMatch, rightMatch) = (expression.Match(left), expression.Match(right));
        return leftMatch.Success && rightMatch.Success
            && placeholders.Where(name => name != VersionPlaceholder).All(name => leftMatch.Groups[NameGroup(name)].Value == rightMatch.Groups[NameGroup(name)].Value);
    }

    public string CreateName(string version, DateTime? time, DocumentValues values) => Placeholder().Replace(pattern, match => match.Groups["name"].Value switch
    {
        VersionPlaceholder => version,
        "yyyy" => $"{time:yyyy}",
        "mm" => $"{time:MM}",
        "dd" => $"{time:dd}",
        "quarter" => $"{QuarterOf(time!.Value.Month)}",
        var part when IsCalculated(part) => values.Calculated[part[..^CalculationMark.Length]],
        var field => values.Fields[field],
    });

    private string Describe(string placeholder) => placeholder switch
    {
        "yyyy" => @"(?<yyyy>\d{4})",
        "mm" or "dd" => $@"(?<{placeholder}>\d{{2}})",
        "quarter" => "(?<quarter>[1-4])",
        VersionPlaceholder => "(?<version>[a-z0-9.]+)",
        _ => $"(?<{NameGroup(placeholder)}>[a-z0-9._-]+)",
    };

    private static int QuarterOf(int month) => (month + 2) / 3;

    private static bool IsPlaceholder(int position) => position % 2 == 1;

    private static bool IsCalculated(string placeholder) => placeholder.EndsWith(CalculationMark, StringComparison.Ordinal);

    private static string NameGroup(string placeholder) => placeholder.Replace(".", "__").Replace(CalculationMark, "___");

    [GeneratedRegex(@"\{(?<name>[a-zA-Z_][a-zA-Z0-9_.]*(?:\(\))?)\}")]
    private static partial Regex Placeholder();
}
