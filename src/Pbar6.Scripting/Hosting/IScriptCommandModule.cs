using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Scripting.Hosting;

public interface IScriptCommandModule
{
    void RegisterCommands(IServiceCollection services);
}
