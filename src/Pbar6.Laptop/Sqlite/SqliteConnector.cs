using Pbar6.Laptop.Sqlite.Provider;
using Pbar6.Sql.Access;
using Pbar6.Sql.Access.Batching;

namespace Pbar6.Laptop.Sqlite;

public static class SqliteConnector
{
    public static SqlDatabase Connect(string file) => new(SqliteFactory.Instance, file, new SqliteDialect(), new RowByRowBatcher());
}
