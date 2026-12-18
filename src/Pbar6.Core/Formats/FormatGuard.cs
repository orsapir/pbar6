using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Formats;

public sealed class FormatGuard(FormatProfile profile, IReadOnlySet<string> fieldsWithNewFormat)
{
    public string? FindUnknownFormat(string target, RecordChange change)
    {
        if (change.Kind == ChangeKind.Remove || !profile.Targets.TryGetValue(target, out var known)) return null;
        return change.NewValues.Select(field => DescribeUnknownFormat(target, field.Key, field.Value, known)).FirstOrDefault(problem => problem is not null)
            ?? (change.Kind == ChangeKind.Add ? DescribeMissingField(target, change, known) : null);
    }

    private string? DescribeUnknownFormat(string target, string name, JsonNode? value, TargetFormats known)
    {
        if (fieldsWithNewFormat.Contains(name) || !known.Fields.TryGetValue(name, out var formats)) return null;
        var format = FormatClassifier.Describe(value);
        return formats.Allows(format)
            ? null
            : $"the format of {name} in {target} would change from {formats.Example} ({string.Join(" or ", formats.Seen)}) to {FormatClassifier.Shorten(value)} ({format})";
    }

    private string? DescribeMissingField(string target, RecordChange change, TargetFormats known)
    {
        if (known.RecordCount == 0) return null;
        var missing = known.FieldsInEveryRecord.FirstOrDefault(name => !change.NewValues.ContainsKey(name) && !fieldsWithNewFormat.Contains(name));
        return missing is null ? null : $"the new record in {target} has no {missing}, but every stored record has one";
    }
}
