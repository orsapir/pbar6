using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Scripting.OwnTables;

public sealed class TaskTablesModule : IOwnTablesModule
{
    public IEnumerable<NeededTables> Describe(PlatformSettings settings, DataSourceCatalog dataSources) =>
        [new NeededTables(settings.TaskStorage, TaskTables.ForRuns(dataSources.ConnectExactly<SqlDatabase>(settings.TaskStorage)))];
}
