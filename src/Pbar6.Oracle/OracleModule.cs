using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Oracle;

public sealed class OracleModule : IDataSourceModule
{
    public void Register(IServiceCollection services) => services.AddSingleton<IDataSourceType, OracleType>();
}
