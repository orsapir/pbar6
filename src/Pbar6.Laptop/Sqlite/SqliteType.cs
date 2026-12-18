using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Sql.Access;

namespace Pbar6.Laptop.Sqlite;

public sealed class SqliteType : IDataSourceTypeOf<SqlDatabase>
{
    public string Name => "sqlite";

    public string Description => "A database in one file, for a laptop. 'connection' is the file";

    public SqlDatabase Connect(string name, DataSourceSettings settings) => SqliteConnector.Connect(settings.ReadConnectionText());

    public async Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation)
    {
        var version = await Connect(name, settings).Query(session => session.Read("select sqlite_version()", row => row.Text(0)), cancellation);
        return new ServerDescription("SQLite", version.Single(), true);
    }
}
