using Pbar6.Core.Execution.Observing;
using Pbar6.TestData.Indices;

namespace Pbar6.Tests.World.Disturbances;

public sealed class RunsJobDuringRun(IOrderIndex index, Func<Task> beforeSwitch, int startAfterPoints, bool keepsOldIndex) : IExecutionObserver
{
    private int points;
    private Task job = Task.CompletedTask;

    public Task Job => job;

    public Task Reached(ExecutionPoint point)
    {
        if (Interlocked.Increment(ref points) == startAfterPoints) job = Task.Run(() => new ReindexJob(index).Run(index.MainIndex, index.NextIndex, beforeSwitch, keepsOldIndex));
        return Task.CompletedTask;
    }
}
