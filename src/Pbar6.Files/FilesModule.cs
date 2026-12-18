using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Files;

public sealed class FilesModule : IDataSourceModule
{
    public void Register(IServiceCollection services) => services.AddSingleton<IDataSourceType, FilesType>();
}
