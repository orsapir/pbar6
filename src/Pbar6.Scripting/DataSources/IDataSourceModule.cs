using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Scripting.DataSources;

public interface IDataSourceModule
{
    void Register(IServiceCollection services);
}
