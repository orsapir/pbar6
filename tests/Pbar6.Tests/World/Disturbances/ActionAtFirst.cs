using Pbar6.Core.Execution.Observing;

namespace Pbar6.Tests.World.Disturbances;

public sealed class ActionAtFirst(ExecutionPoint wanted, Func<Task> action) : IExecutionObserver
{
    private int times;

    public Task Reached(ExecutionPoint point) => point == wanted && Interlocked.Increment(ref times) == 1 ? action() : Task.CompletedTask;
}
