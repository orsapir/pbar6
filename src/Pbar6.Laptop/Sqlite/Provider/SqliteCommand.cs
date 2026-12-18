using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Pbar6.Laptop.Sqlite.Native;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteCommand(SqliteConnection connection) : DbCommand
{
    private readonly SqliteParameterCollection parameters = [];
    private IntPtr statement;

    [AllowNull]
    public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection? DbConnection { get; set; } = connection;
    protected override DbParameterCollection DbParameterCollection => parameters;
    protected override DbTransaction? DbTransaction { get; set; }

    public override void Cancel()
    {
    }

    public override void Prepare()
    {
        if (statement != IntPtr.Zero) return;
        if (SqliteNative.Prepare(connection.Handle, SqliteNative.ToUtf8(CommandText), -1, out statement, IntPtr.Zero) != SqliteNative.Ok) throw connection.CreateException();
    }

    public override int ExecuteNonQuery()
    {
        Start();
        while (Step()) { }
        var changedRows = SqliteNative.ChangedRows(connection.Handle);
        _ = SqliteNative.Reset(statement);
        return changedRows;
    }

    public override object? ExecuteScalar()
    {
        using var reader = ExecuteReader();
        return reader.Read() ? reader.GetValue(0) : null;
    }

    internal bool Step() => SqliteNative.Step(statement) switch
    {
        SqliteNative.RowAvailable => true,
        SqliteNative.Done => false,
        _ => throw FailAndReset(),
    };

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        Start();
        return new SqliteDataReader(this, statement);
    }

    protected override DbParameter CreateDbParameter() => new SqliteParameter();

    protected override void Dispose(bool disposing)
    {
        if (statement != IntPtr.Zero) _ = SqliteNative.FinalizeStatement(statement);
        statement = IntPtr.Zero;
        base.Dispose(disposing);
    }

    private void Start()
    {
        Prepare();
        _ = SqliteNative.Reset(statement);
        foreach (SqliteParameter parameter in parameters)
        {
            var index = SqliteNative.FindParameter(statement, SqliteNative.ToUtf8(":" + parameter.ParameterName));
            if (index > 0 && Bind(index, parameter.Value) != SqliteNative.Ok) throw connection.CreateException();
        }
    }

    private int Bind(int index, object? value)
    {
        switch (value)
        {
            case null or DBNull:
                return SqliteNative.BindNull(statement, index);
            case string text:
                var bytes = Encoding.UTF8.GetBytes(text);
                return SqliteNative.BindText(statement, index, bytes, bytes.Length, SqliteNative.CopyText);
            case double or float or decimal:
                return SqliteNative.BindFloat(statement, index, Convert.ToDouble(value, CultureInfo.InvariantCulture));
            default:
                return SqliteNative.BindInteger(statement, index, Convert.ToInt64(value, CultureInfo.InvariantCulture));
        }
    }

    private SqliteException FailAndReset()
    {
        var problem = connection.CreateException();
        _ = SqliteNative.Reset(statement);
        return problem;
    }
}
