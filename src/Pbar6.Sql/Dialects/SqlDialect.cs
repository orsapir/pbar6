using System.Data;
using System.Data.Common;

namespace Pbar6.Sql.Dialects;

public abstract class SqlDialect
{
    public abstract string TimeFormat { get; }

    public abstract string NumberType { get; }

    public abstract string ShortTextType { get; }

    public abstract string LongTextType { get; }

    public abstract string ColumnType(Type type);

    public abstract string CurrentTimeInMilliseconds { get; }

    public abstract string SelectTableNames { get; }

    public abstract string FromNothing { get; }

    public virtual string? SelectPartitionColumn => null;

    public virtual bool CanCancelStatements => true;

    public abstract string SkipRowsLockedByOthers { get; }

    public abstract IsolationLevel SnapshotIsolation { get; }

    public virtual void Configure(DbCommand command)
    {
    }

    public virtual void ForgetAfterUse(DbCommand command)
    {
    }

    public virtual void KeepOutOfPool(DbConnection connection)
    {
    }

    public abstract string EqualsIncludingNull(string column, string parameter);

    public abstract string LimitRows(string select, int rows);

    public abstract string Remainder(string dividend, int divisor);

    public abstract string TruncateToMinute(string column);

    public abstract string CreateTableIfMissing(string table, string columns);

    public abstract bool IsUniqueViolation(DbException problem);

    public abstract bool IsMissingTable(DbException problem);

    public abstract bool IsTransient(DbException problem);

    public virtual bool IsCancel(DbException problem) => false;

    public abstract object ToParameter(JsonNode? value, Type type);

    public abstract JsonNode? FromColumn(object value, Type type);

    public abstract JsonNode? AsStored(JsonNode? value);
}
