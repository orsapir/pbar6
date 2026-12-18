using Pbar6.Core.Execution.Observing;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class DyingWorker : IScenario
{
    private const int Deaths = 6;

    public string Name => $"a worker that dies {Deaths} times loses nothing";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        var random = new Random(1);
        for (var death = 0; death < Deaths; death++)
        {
            try
            {
                await world.RunToEnd(new DiesAfterSomePoints(random.Next(5, 60)), cancellation);
                break;
            }
            catch (WorkerDiedException)
            {
            }
        }
        await world.RunToEnd(null, cancellation);
        return ScenarioResult.From(await OutcomeVerifier.FindProblems(world, sample, cancellation), "Every record was done once");
    }

    private sealed class DiesAfterSomePoints(int points) : IExecutionObserver
    {
        private int reached;

        public Task Reached(ExecutionPoint point) => Interlocked.Increment(ref reached) >= points ? throw new WorkerDiedException() : Task.CompletedTask;
    }

    private sealed class WorkerDiedException : Exception;
}
