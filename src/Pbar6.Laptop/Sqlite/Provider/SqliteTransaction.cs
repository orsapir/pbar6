using System.Data;
using System.Data.Common;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteTransaction : DbTransaction
{
    private readonly SqliteConnection connection;
    private bool isOpen = true;

    internal SqliteTransaction(SqliteConnection connection, IsolationLevel isolationLevel)
    {
        this.connection = connection;
        IsolationLevel = isolationLevel;
        connection.Execute(isolationLevel == IsolationLevel.Snapshot ? "begin" : "begin immediate");
    }

    public override IsolationLevel IsolationLevel { get; }

    protected override DbConnection DbConnection => connection;

    public override void Commit() => End("commit");

    public override void Rollback() => End("rollback");

    protected override void Dispose(bool disposing)
    {
        if (isOpen && connection.State == ConnectionState.Open) Rollback();
        base.Dispose(disposing);
    }

    private void End(string statement)
    {
        connection.Execute(statement);
        isOpen = false;
    }
}
