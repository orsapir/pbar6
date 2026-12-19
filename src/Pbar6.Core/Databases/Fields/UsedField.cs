namespace Pbar6.Core.Databases.Fields;

public sealed record UsedField(string Name, Type Type, bool MayBeEmpty)
{
    public FieldKind Kind { get; } = FieldKinds.Of(Type);
}
