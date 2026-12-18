using Pbar6.Core.Execution.Observing;

namespace Pbar6.Tests.World.Disturbances;

public sealed class ActionAfterFirstWrite(Func<Task> action) : IExecutionObserver
{
    private int writes;

    public Task Reached(ExecutionPoint point) => point == ExecutionPoint.AfterWrite && Interlocked.Increment(ref writes) == 1 ? action() : Task.CompletedTask;
}
