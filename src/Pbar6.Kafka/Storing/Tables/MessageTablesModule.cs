using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data.Topics;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.OwnTables;
using Pbar6.Sql.Access;

namespace Pbar6.Kafka.Storing.Tables;

public sealed class MessageTablesModule : IOwnTablesModule
{
    public IEnumerable<NeededTables> Describe(PlatformSettings settings, DataSourceCatalog dataSources) =>
        from store in settings.Topics.Values.Select(topic => topic.Store).OfType<MessageStoreSettings>()
        select new NeededTables(store.DataSource, MessageTable.ForStore(dataSources.ConnectExactly<SqlDatabase>(store.DataSource), store.Table));
}
