using Pbar6.Core.Execution.Load;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Scripting.Connecting;

public sealed class GrafanaLoadSignals(PlatformSettings settings, DataSourceCatalog dataSources, GrafanaConnector grafana) : ILoadSignals
{
    public IReadOnlyList<ILoadSignal> FindAll() =>
        (from name in dataSources.UsedNames
         let load = settings.FindDataSource(name).Load
         where load is not null
         select grafana.CreateSignal(name, load)).ToList();
}
