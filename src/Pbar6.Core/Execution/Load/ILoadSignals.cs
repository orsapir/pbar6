namespace Pbar6.Core.Execution.Load;

public interface ILoadSignals
{
    IReadOnlyList<ILoadSignal> FindAll();
}
