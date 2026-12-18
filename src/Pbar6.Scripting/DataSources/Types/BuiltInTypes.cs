using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Scripting.DataSources.Types;

public sealed class BuiltInTypes : IDataSourceModule
{
    public void Register(IServiceCollection services)
    {
        services.AddSingleton<IDataSourceType, ElasticsearchType>();
        services.AddSingleton<IDataSourceType, ApiType>();
    }
}
