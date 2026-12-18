namespace Pbar6.Core.Execution.Load;

public interface ILoadSignal
{
    string Name { get; }

    Task<LoadLevel> Read(CancellationToken cancellation);
}
