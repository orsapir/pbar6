using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Pbar6.Laptop.Sqlite.Native;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteConnection : DbConnection
{
    private ConnectionState state = ConnectionState.Closed;

    internal IntPtr Handle { get; private set; }

    [AllowNull]
    public override string ConnectionString { get; set; } = "";

    public override string Database => "main";

    public override string DataSource => ConnectionString;

    public override string ServerVersion => "3";

    public override ConnectionState State => state;

    public override void Open()
    {
        Handle = SqliteHandlePool.Rent(ConnectionString);
        state = ConnectionState.Open;
        Execute("pragma journal_mode = wal");
        Execute("pragma synchronous = off");
    }

    public override void Close()
    {
        if (Handle != IntPtr.Zero) SqliteHandlePool.Return(ConnectionString, Handle);
        Handle = IntPtr.Zero;
        state = ConnectionState.Closed;
    }

    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();

    internal SqliteException CreateException() => new(SqliteNative.FromUtf8(SqliteNative.LastMessage(Handle)), SqliteNative.LastCode(Handle));

    internal void Execute(string sql)
    {
        using var command = CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new SqliteTransaction(this, isolationLevel);

    protected override DbCommand CreateDbCommand() => new SqliteCommand(this);

    protected override void Dispose(bool disposing)
    {
        Close();
        base.Dispose(disposing);
    }
}
