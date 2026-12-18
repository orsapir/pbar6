using Pbar6.Hermetic.Building;
using Pbar6.Scripting.Hosting;

namespace Pbar6.Hermetic.Commands;

public static class HermeticCommandLine
{
    public static Task<int> Run<TCommon>(ChainDefinition<TCommon> definition, string[] words) where TCommon : class => CommandHost.Run(words, services => services.AddChain(definition));
}
