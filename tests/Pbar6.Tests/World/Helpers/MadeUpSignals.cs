using Pbar6.Core.Execution.Load;

namespace Pbar6.Tests.World.Helpers;

public sealed class MadeUpSignals(params ILoadSignal[] signals) : ILoadSignals
{
    public IReadOnlyList<ILoadSignal> FindAll() => signals;
}
