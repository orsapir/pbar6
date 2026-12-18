namespace Pbar6.Core.Databases.Targets;

public sealed class FieldSelection
{
    public static readonly FieldSelection WholeRecord = new(null);

    private FieldSelection(IReadOnlySet<string>? names) => Names = names;

    public IReadOnlySet<string>? Names { get; }

    public static FieldSelection Only(IEnumerable<string> names) => new(names.ToHashSet());
}
