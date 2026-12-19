namespace Pbar6.Core.Databases.Fields.Inspecting;

public interface IInspectableFields
{
    Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation);
}
