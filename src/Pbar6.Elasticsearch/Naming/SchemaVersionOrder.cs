using System.Text.RegularExpressions;

namespace Pbar6.Elasticsearch.Naming;

public sealed partial class SchemaVersionOrder : IComparer<string?>
{
    public static readonly SchemaVersionOrder Instance = new();

    public int Compare(string? left, string? right) =>
        ReadNumbers(left).Zip(ReadNumbers(right), (a, b) => a.CompareTo(b)).FirstOrDefault(order => order != 0) is var byNumber and not 0 ? byNumber : string.CompareOrdinal(left, right);

    private static IEnumerable<long> ReadNumbers(string? version) => Digits().Matches(version ?? "").Select(match => long.Parse(match.Value));

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
