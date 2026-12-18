namespace Pbar6.Laptop.Simulation;

public interface IScenario
{
    string Name { get; }

    Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation);
}
