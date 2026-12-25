using System.Data.Common;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Tables;

public sealed class TableFieldInspector(SqlDatabase database, string table) : IInspectableFields
{
    public async Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation)
    {
        try
        {
            var columns = await database.Query(session => session.DescribeColumns($"select * from {table} where 1 = 0"), cancellation);
            var kinds = columns.ToDictionary(column => column.Name, column => FieldKinds.Of(column.Type), StringComparer.OrdinalIgnoreCase);
            return [.. fields.Select(field => FindConcern(usage, field, kinds)).OfType<FieldConcern>(), .. usage == FieldUsage.Copies ? FindForgotten(kinds.Keys, fields) : []];
        }
        catch (DbException problem)
        {
            return [new FieldConcern("every column", Concern.CertainlyWrong, $"{table} can't be read: {problem.Message}")];
        }
    }

    private FieldConcern? FindConcern(FieldUsage usage, UsedField field, IReadOnlyDictionary<string, FieldKind> kinds)
    {
        if (!kinds.TryGetValue(field.Name, out var kind)) return new FieldConcern(field.Name, Concern.CertainlyWrong, $"{table} has no such column");
        if (kind == FieldKind.Unknown || kind == field.Kind || field.Kind is FieldKind.Unknown or FieldKind.YesNo) return null;
        if (field.Kind != FieldKind.Text) return new FieldConcern(field.Name, Concern.CertainlyWrong, $"the script says {Describe(field.Kind)}, but the column holds {Describe(kind)}");
        return usage == FieldUsage.Writes ? new FieldConcern(field.Name, Concern.ProbablyWrong, $"the script writes a text, but the column holds {Describe(kind)}") : null;
    }

    private IEnumerable<FieldConcern> FindForgotten(IEnumerable<string> columns, IReadOnlyList<UsedField> fields) =>
        columns.Where(column => !fields.Any(field => string.Equals(field.Name, column, StringComparison.OrdinalIgnoreCase)))
            .Select(column => new FieldConcern(column, Concern.CertainlyWrong, $"{table} has this column, but the script does not name it, so the copy would lose it"));

    private static string Describe(FieldKind kind) => kind switch { FieldKind.Number => "a number", FieldKind.Time => "a time", _ => "a text" };
}
