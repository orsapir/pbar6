using Pbar6.Core.Databases.Fields.Inspecting;

namespace Pbar6.Core.Databases.Fields;

public sealed record DataUse(string Place, FieldUsage Usage, IReadOnlyList<UsedField> Fields, IInspectableFields? Data);
