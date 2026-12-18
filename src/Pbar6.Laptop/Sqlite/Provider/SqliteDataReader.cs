using System.Collections;
using System.Data.Common;
using System.Globalization;
using Pbar6.Laptop.Sqlite.Native;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteDataReader : DbDataReader
{
    private readonly SqliteCommand command;
    private readonly IntPtr statement;
    private readonly bool hasRows;
    private bool firstRowIsWaiting;
    private bool isClosed;

    internal SqliteDataReader(SqliteCommand command, IntPtr statement)
    {
        this.command = command;
        this.statement = statement;
        hasRows = firstRowIsWaiting = command.Step();
    }

    public override int Depth => 0;

    public override int FieldCount => SqliteNative.CountColumns(statement);

    public override bool HasRows => hasRows;

    public override bool IsClosed => isClosed;

    public override int RecordsAffected => -1;

    public override object this[int ordinal] => GetValue(ordinal);

    public override object this[string name] => GetValue(GetOrdinal(name));

    public override bool Read()
    {
        if (!hasRows) return false;
        if (!firstRowIsWaiting) return command.Step();
        firstRowIsWaiting = false;
        return true;
    }

    public override bool NextResult() => false;

    public override void Close()
    {
        if (!isClosed) _ = SqliteNative.Reset(statement);
        isClosed = true;
    }

    public override object GetValue(int ordinal) => SqliteNative.ColumnType(statement, ordinal) switch
    {
        SqliteNative.NullType => DBNull.Value,
        SqliteNative.IntegerType => SqliteNative.ColumnInteger(statement, ordinal),
        SqliteNative.FloatType => SqliteNative.ColumnFloat(statement, ordinal),
        _ => SqliteNative.FromUtf8(SqliteNative.ColumnText(statement, ordinal)),
    };

    public override bool IsDBNull(int ordinal) => SqliteNative.ColumnType(statement, ordinal) == SqliteNative.NullType;

    public override string GetName(int ordinal) => SqliteNative.FromUtf8(SqliteNative.ColumnName(statement, ordinal));

    public override int GetOrdinal(string name) => Enumerable.Range(0, FieldCount).First(ordinal => GetName(ordinal) == name);

    public override Type GetFieldType(int ordinal) => GetValue(ordinal).GetType();

    public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;

    public override int GetValues(object[] values)
    {
        var count = Math.Min(values.Length, FieldCount);
        for (var ordinal = 0; ordinal < count; ordinal++) values[ordinal] = GetValue(ordinal);
        return count;
    }

    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();

    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();

    public override DateTime GetDateTime(int ordinal) => DateTime.Parse(GetString(ordinal), CultureInfo.InvariantCulture);

    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override Guid GetGuid(int ordinal) => Guid.Parse(GetString(ordinal));

    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal), CultureInfo.InvariantCulture);

    public override string GetString(int ordinal) => Convert.ToString(GetValue(ordinal), CultureInfo.InvariantCulture)!;

    public override IEnumerator GetEnumerator() => new DbEnumerator(this);
}
