using System.Data.Common;
using System.Globalization;

namespace Pbar6.Sql.Access;

public sealed class SqlRow(DbDataReader reader)
{
    public object Value(int column) => reader.GetValue(column);

    public string Text(int column) => Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture)!;

    public string? TextOrNull(int column) => reader.IsDBNull(column) ? null : Text(column);

    public IReadOnlyList<(string Name, object Value)> ReadNamedValues() => Enumerable.Range(0, reader.FieldCount).Select(column => (reader.GetName(column), reader.GetValue(column))).ToList();

    public long? NumberOrNull(int column) => reader.IsDBNull(column) ? null : Number(column);

    public long Number(int column) => Convert.ToInt64(reader.GetValue(column), CultureInfo.InvariantCulture);
}
