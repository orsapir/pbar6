namespace Pbar6.Core.Execution.Observing;

public interface IExecutionObserver
{
    Task Reached(ExecutionPoint point);
}
