namespace Pbar6.Core.Execution.Load;

public sealed class NoLoadSignals : ILoadSignals
{
    public IReadOnlyList<ILoadSignal> FindAll() => [];
}
