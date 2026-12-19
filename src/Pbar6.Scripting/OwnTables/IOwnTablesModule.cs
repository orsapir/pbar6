using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Scripting.OwnTables;

public interface IOwnTablesModule
{
    IEnumerable<NeededTables> Describe(PlatformSettings settings, DataSourceCatalog dataSources);
}
