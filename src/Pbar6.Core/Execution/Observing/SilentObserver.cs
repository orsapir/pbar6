namespace Pbar6.Core.Execution.Observing;

public sealed class SilentObserver : IExecutionObserver
{
    public Task Reached(ExecutionPoint point) => Task.CompletedTask;
}
