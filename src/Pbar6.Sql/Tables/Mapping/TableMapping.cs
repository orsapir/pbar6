using System.Globalization;
using Pbar6.Sql.Access;
using Pbar6.Sql.Dialects;

namespace Pbar6.Sql.Tables.Mapping;

public sealed record TableMapping(string Table, ColumnMapping IdColumn, IReadOnlyList<ColumnMapping> Columns)
{
    private const int EstimatedBytesPerSimpleValue = 16;

    public string ColumnList => string.Join(", ", Columns.Select(column => column.Name));

    public object ToIdParameter(string id) => IdColumn.Type == typeof(long) ? long.Parse(id, CultureInfo.InvariantCulture) : id;

    public ColumnMapping FindColumn(string name) => Columns.First(column => column.Name == name);

    public JsonObject ReadFields(SqlRow row, SqlDialect dialect) =>
        new(Columns.Select((column, index) => KeyValuePair.Create(column.Name, dialect.FromColumn(row.Value(index), column.Type))));

    public string ReadId(SqlRow row) => row.Text(Columns.TakeWhile(column => column.Name != IdColumn.Name).Count());

    public long EstimateBytes(SqlRow row) => Enumerable.Range(0, Columns.Count).Sum(index => row.Value(index) is string text ? text.Length * (long)sizeof(char) : EstimatedBytesPerSimpleValue);
}
