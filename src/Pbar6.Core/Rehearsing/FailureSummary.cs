using System.Text.RegularExpressions;

namespace Pbar6.Core.Rehearsing;

public sealed partial class FailureSummary(string exampleId, string exampleReason)
{
    public string ExampleId => exampleId;

    public string ExampleReason => exampleReason;

    public long Count { get; set; }

    public static string FindKind(string reason, string id) => Numbers().Replace(reason.Replace(id, "#"), "#");

    [GeneratedRegex(@"\d+")]
    private static partial Regex Numbers();
}
