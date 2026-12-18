using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.DataSources.Types;

public interface IDataSourceTypeOf<out TConnection> : IDataSourceType where TConnection : class
{
    TConnection Connect(string name, DataSourceSettings settings);
}
