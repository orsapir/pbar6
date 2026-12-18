using Pbar6.Core.Records.Writing;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables;

public sealed class TableStatementBuilder(TableMapping mapping, SqlDialect dialect)
{
    private readonly string unchangedSince = string.Join(" and ", mapping.Columns.Select((column, index) =>
        column == mapping.IdColumn ? $"{column.Name} = :seen{index}" : dialect.EqualsIncludingNull(column.Name, $":seen{index}")));

    public TableStatement Build(RecordChange change) => change.Kind switch
    {
        ChangeKind.Add => BuildInsert(change),
        ChangeKind.Remove => new TableStatement($"delete from {mapping.Table} where {unchangedSince}", [.. SeenArguments(change.Seen!)]),
        _ => BuildUpdate(change),
    };

    private TableStatement BuildInsert(RecordChange change)
    {
        var columns = change.NewValues.Select(field => field.Key).ToList();
        return new TableStatement(
            $"insert into {mapping.Table} ({string.Join(", ", columns)}) values ({string.Join(", ", columns.Select((_, index) => $":new{index}"))})",
            [.. NewValueArguments(change)]);
    }

    private TableStatement BuildUpdate(RecordChange change)
    {
        var assignments = change.NewValues.Select((field, index) => $"{field.Key} = :new{index}").Concat(change.FieldsToDrop.Select(column => $"{column} = null"));
        return new TableStatement(
            $"update {mapping.Table} set {string.Join(", ", assignments)} where {unchangedSince}",
            [.. NewValueArguments(change), .. SeenArguments(change.Seen!)]);
    }

    private IEnumerable<SqlArgument> NewValueArguments(RecordChange change) =>
        change.NewValues.Select((field, index) => new SqlArgument($"new{index}", dialect.ToParameter(field.Value, mapping.FindColumn(field.Key).Type)));

    private IEnumerable<SqlArgument> SeenArguments(StoredRecord seen)
    {
        var values = (JsonObject)seen.ChangeMarker;
        return mapping.Columns.Select((column, index) => new SqlArgument($"seen{index}", dialect.ToParameter(values[column.Name], column.Type)));
    }
}
