using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Scripting.DataSources;

public static class DataSourceModules
{
    public static IServiceCollection AddDataSourceTypes(this IServiceCollection services)
    {
        foreach (var module in Modules.FindAll<IDataSourceModule>()) module.Register(services);
        return services;
    }
}
