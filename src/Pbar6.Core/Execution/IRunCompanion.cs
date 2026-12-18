namespace Pbar6.Core.Execution;

public interface IRunCompanion
{
    Task Accompany(CancellationToken cancellation);
}
