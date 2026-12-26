using System.Data;
using System.Data.Common;
using System.Globalization;
using Oracle.ManagedDataAccess.Client;
using Pbar6.Sql.Dialects;

namespace Pbar6.Oracle;

public sealed class OracleDialect : SqlDialect
{
    private const int WholeLongText = -1;
    private const string UtcNow = "sys_extract_utc(systimestamp)";
    private const int FirstDriverThatCancelsSafely = 23;

    public static bool DriverCancelsSafely { get; } = typeof(OracleConnection).Assembly.GetName().Version!.Major >= FirstDriverThatCancelsSafely;

    public override bool CanCancelStatements => DriverCancelsSafely;

    public override string TimeFormat => "yyyy-MM-ddTHH:mm:ss.fffffff";

    public override string NumberType => "number(19)";

    public override string ShortTextType => "varchar2(400 char)";

    public override string LongTextType => "clob";

    public override string ColumnType(Type type) =>
        type == typeof(string) ? ShortTextType
        : type == typeof(DateTime) ? "timestamp(3)"
        : type == typeof(bool) ? "number(1)"
        : type == typeof(double) || type == typeof(decimal) ? "number"
        : NumberType;

    public override string CurrentTimeInMilliseconds =>
        $"((trunc({UtcNow}) - date '1970-01-01') * 86400000 + to_number(to_char({UtcNow}, 'SSSSS')) * 1000 + to_number(to_char({UtcNow}, 'FF3')))";

    public override string FromNothing => "from dual";

    public override string SelectTableNames => "select TABLE_NAME from USER_TABLES union select VIEW_NAME from USER_VIEWS union select SYNONYM_NAME from USER_SYNONYMS order by 1";

    public override string? SelectPartitionColumn => """
        select key.COLUMN_NAME
        from ALL_PART_KEY_COLUMNS key
        where trim(key.OBJECT_TYPE) = 'TABLE' and key.COLUMN_POSITION = 1 and (key.OWNER, key.NAME) in (
          select coalesce(:table_owner, sys_context('userenv', 'current_schema')), :table_name from dual
          union all
          select TABLE_OWNER, TABLE_NAME from ALL_SYNONYMS where SYNONYM_NAME = :table_name and OWNER in (coalesce(:table_owner, sys_context('userenv', 'current_schema')), 'PUBLIC'))
        """.ReplaceLineEndings("\n");

    public override string SkipRowsLockedByOthers => " for update skip locked";

    public override IsolationLevel SnapshotIsolation => IsolationLevel.Serializable;

    public override void Configure(DbCommand command)
    {
        var oracleCommand = (OracleCommand)command;
        oracleCommand.BindByName = true;
        oracleCommand.InitialLOBFetchSize = WholeLongText;
        foreach (OracleParameter parameter in oracleCommand.Parameters) OracleParameterTypes.Apply(parameter, [parameter.Value]);
    }

    public override void ForgetAfterUse(DbCommand command) => ((OracleCommand)command).AddToStatementCache = false;

    public override void KeepOutOfPool(DbConnection connection) => OracleConnection.ClearPool((OracleConnection)connection);

    public override string EqualsIncludingNull(string column, string parameter) => $"decode({column}, {parameter}, 1, 0) = 1";

    public override string LimitRows(string select, int rows) => $"select * from ({select}) where rownum <= {rows}";

    public override string Remainder(string dividend, int divisor) => $"mod({dividend}, {divisor})";

    public override string TruncateToMinute(string column) => $"trunc({column}, 'MI')";

    public override string CreateTableIfMissing(string table, string columns) => $"""
        declare
          already_there exception;
          pragma exception_init(already_there, -955);
        begin
          execute immediate 'create table {table} ({columns})';
        exception
          when already_there then null;
        end;
        """.ReplaceLineEndings("\n");

    public override bool IsUniqueViolation(DbException problem) => ListNumbers(problem).Contains(OracleProblems.UniqueConstraintViolated);

    public override bool IsMissingTable(DbException problem) => ListNumbers(problem).Contains(OracleProblems.TableIsMissing);

    public override bool IsTransient(DbException problem) => problem.IsTransient || ListNumbers(problem).Any(OracleProblems.Transient.Contains);

    public override bool IsCancel(DbException problem) => ListNumbers(problem).Contains(OracleProblems.StatementCancelled);

    public override object ToParameter(JsonNode? value, Type type)
    {
        if (AsStored(value) is not { } stored) return DBNull.Value;
        if (type == typeof(bool)) return stored.GetValue<bool>() ? 1m : 0m;
        if (type == typeof(DateTime)) return DateTime.Parse(stored.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        if (type == typeof(string)) return stored.GetValue<string>();
        return decimal.Parse(stored.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public override JsonNode? FromColumn(object value, Type type) => value switch
    {
        DBNull => null,
        DateTime time => JsonValue.Create(time.ToString(TimeFormat, CultureInfo.InvariantCulture)),
        string text => JsonValue.Create(text),
        _ when type == typeof(bool) => JsonValue.Create(Convert.ToInt32(value, CultureInfo.InvariantCulture) != 0),
        _ when type == typeof(long) => JsonValue.Create(Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        _ => JsonValue.Create(Convert.ToDecimal(value, CultureInfo.InvariantCulture)),
    };

    public override JsonNode? AsStored(JsonNode? value) => value is JsonValue text && text.TryGetValue<string>(out var content) && content.Length == 0 ? null : value;

    private static IEnumerable<int> ListNumbers(DbException problem) => problem is OracleException oracleProblem ? oracleProblem.Errors.Cast<OracleError>().Select(error => error.Number).Append(oracleProblem.Number) : [];
}
