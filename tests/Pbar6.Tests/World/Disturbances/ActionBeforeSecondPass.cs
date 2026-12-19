using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;

namespace Pbar6.Tests.World.Disturbances;

public sealed class ActionBeforeSecondPass(TestWorld world, Func<Task> action, string scriptName = "orders-country") : IExecutionObserver
{
    private readonly Lazy<Task> doneOnce = new(action);

    public async Task Reached(ExecutionPoint point)
    {
        if (point != ExecutionPoint.ChunkClaimed) return;
        var run = await world.Storage.Runs.FindNewest(scriptName, CancellationToken.None);
        if (run!.Phase == RunPhase.SecondPass) await doneOnce.Value;
    }
}
