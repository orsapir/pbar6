using Pbar6.Hermetic.Building;

namespace Pbar6.Hermetic;

public static class Hermeticity
{
    public static ChainStart<TCommon> Chain<TCommon>(string name) where TCommon : class => new(new ChainDefinition<TCommon>(name));
}
