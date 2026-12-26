using System.Globalization;
using Pbar6.Core.Formats;

namespace Pbar6.Hermetic.Checking;

public static class PatternDetector
{
    public const string MissingOnRight = "missing on the right";
    public const string MissingOnLeft = "missing on the left";
    public const string TwiceOnRight = "in two indices on the right";
    public const string TwiceOnLeft = "in two indices on the left";

    private const decimal RoundingTolerance = 0.000000001m;

    private static readonly decimal[] KnownFactors = [10, 100, 1_000, 1_000_000];

    public static string Describe(JsonNode? left, JsonNode? right)
    {
        if (right is null) return "right is empty";
        if (left is null) return "left is empty";
        if (TryReadNumber(left) is { } leftNumber && TryReadNumber(right) is { } rightNumber) return DescribeNumbers(leftNumber, rightNumber);
        if (TryReadTime(left) is { } leftTime && TryReadTime(right) is { } rightTime) return DescribeTimes(rightTime - leftTime);
        var (leftFormat, rightFormat) = (FormatClassifier.Describe(left), FormatClassifier.Describe(right));
        if (leftFormat != rightFormat) return $"{leftFormat} became {rightFormat}";
        return string.Equals(left.ToString().Trim(), right.ToString().Trim(), StringComparison.OrdinalIgnoreCase) ? "same text, other case or spaces" : "other value";
    }

    private static string DescribeNumbers(decimal left, decimal right)
    {
        if (left != 0 && right != 0)
            foreach (var factor in KnownFactors)
            {
                if (AreNearlyEqual(left * factor, right)) return $"right = left x {factor:0}";
                if (AreNearlyEqual(right * factor, left)) return $"right = left / {factor:0}";
            }
        return Math.Abs(left - right) < 1 ? "small rounding difference" : "other number";
    }

    private static bool AreNearlyEqual(decimal expected, decimal actual) => Math.Abs(expected - actual) <= Math.Abs(expected) * RoundingTolerance;

    private static string DescribeTimes(TimeSpan shift)
    {
        if (shift.Duration() < TimeSpan.FromSeconds(1)) return "less than a second apart";
        return shift.Duration() <= TimeSpan.FromHours(14) && shift.Ticks % TimeSpan.FromMinutes(15).Ticks == 0
            ? $"right is {(shift < TimeSpan.Zero ? "-" : "+")}{shift.Duration().TotalHours.ToString("0.##", CultureInfo.InvariantCulture)} hours"
            : "other time";
    }

    private static decimal? TryReadNumber(JsonNode value) =>
        value.GetValueKind() == JsonValueKind.Number && decimal.TryParse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static DateTimeOffset? TryReadTime(JsonNode value) =>
        FormatClassifier.Describe(value).StartsWith("time as text", StringComparison.Ordinal) && DateTimeOffset.TryParse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) ? time : null;
}
