using Pbar6.Core.Execution.Observing;

namespace Pbar6.Tests.World.Disturbances;

public sealed class UnreliableProcess(Random random, double deathShare, double hangShare, TimeSpan hangTime) : IExecutionObserver
{
    private readonly Lock synchronization = new();
    private bool isDead;

    public async Task Reached(ExecutionPoint point)
    {
        bool hangs;
        lock (synchronization)
        {
            if (isDead || random.NextDouble() < deathShare) isDead = true;
            hangs = !isDead && random.NextDouble() < hangShare;
        }
        if (isDead) throw new ProcessDiedException();
        if (hangs) await Task.Delay(hangTime);
    }
}
