using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.DataSources.Types;

public interface IDataSourceType
{
    string Name { get; }

    string Description { get; }

    Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation);
}
