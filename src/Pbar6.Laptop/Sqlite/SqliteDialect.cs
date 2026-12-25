using System.Data;
using System.Data.Common;
using System.Globalization;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Sql.Dialects;

namespace Pbar6.Laptop.Sqlite;

public sealed class SqliteDialect : SqlDialect
{
    private const string ColumnTimeFormat = "yyyy-MM-dd HH:mm:ss.fff";

    public override string TimeFormat => "yyyy-MM-ddTHH:mm:ss.fff";

    public override string NumberType => "integer";

    public override string ShortTextType => "text";

    public override string LongTextType => "text";

    public override string ColumnType(Type type) =>
        type == typeof(string) || type == typeof(DateTime) ? "text" : type == typeof(double) || type == typeof(decimal) ? "real" : "integer";

    public override string CurrentTimeInMilliseconds => "cast((julianday('now') - 2440587.5) * 86400000 as integer)";

    public override string FromNothing => "";

    public override string SelectTableNames => "select name from sqlite_master where type in ('table', 'view') order by name";

    public override string SkipRowsLockedByOthers => "";

    public override IsolationLevel SnapshotIsolation => IsolationLevel.Snapshot;

    public override string EqualsIncludingNull(string column, string parameter) => $"{column} is {parameter}";

    public override string LimitRows(string select, int rows) => $"{select} limit {rows}";

    public override string Remainder(string dividend, int divisor) => $"{dividend} % {divisor}";

    public override string TruncateToMinute(string column) => $"substr({column}, 1, 16)";

    public override string CreateTableIfMissing(string table, string columns) => $"create table if not exists {table} ({columns})";

    public override bool IsUniqueViolation(DbException problem) => problem is SqliteException { IsUniqueViolation: true };

    public override bool IsMissingTable(DbException problem) => problem is SqliteException { IsMissingTable: true };

    public override bool IsTransient(DbException problem) => problem.IsTransient;

    public override object ToParameter(JsonNode? value, Type type)
    {
        if (value is null) return DBNull.Value;
        if (type == typeof(bool)) return value.GetValue<bool>() ? 1L : 0L;
        if (type == typeof(string)) return value.GetValue<string>();
        if (type == typeof(DateTime)) return DateTime.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal).ToString(ColumnTimeFormat, CultureInfo.InvariantCulture);
        if (type == typeof(long)) return long.Parse(value.ToJsonString(), CultureInfo.InvariantCulture);
        return double.Parse(value.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public override JsonNode? FromColumn(object value, Type type) => value switch
    {
        DBNull => null,
        long number when type == typeof(bool) => JsonValue.Create(number != 0),
        long number => JsonValue.Create(number),
        double number => JsonValue.Create(number),
        string text when type == typeof(DateTime) => JsonValue.Create(text.Replace(' ', 'T')),
        _ => JsonValue.Create((string)value),
    };

    public override JsonNode? AsStored(JsonNode? value) => value;
}
