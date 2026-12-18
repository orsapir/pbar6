using System.Data.Common;

namespace Pbar6.Laptop.Sqlite.Provider;

public sealed class SqliteFactory : DbProviderFactory
{
    public static readonly SqliteFactory Instance = new();

    public override DbConnection CreateConnection() => new SqliteConnection();
}
