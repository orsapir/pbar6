using Pbar6.Core.Execution.Observing;

namespace Pbar6.Tests.World.Disturbances;

public sealed class ActionAtFirst(ExecutionPoint wanted, Func<Task> action, int skip = 0) : IExecutionObserver
{
    private int times;

    public Task Reached(ExecutionPoint point) => point == wanted && Interlocked.Increment(ref times) == skip + 1 ? action() : Task.CompletedTask;
}
