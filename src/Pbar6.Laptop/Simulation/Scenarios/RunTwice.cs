using Pbar6.Core.Runs;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class RunTwice : IScenario
{
    public string Name => "a second run changes nothing";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        await world.RunToEnd(null, cancellation);
        var writtenAgain = (await world.RunToEnd(null, cancellation)).CountsOf(RunPhase.Work).Written;
        return writtenAgain == 0 ? new ScenarioResult(true, "The script can be repeated") : new ScenarioResult(false, $"{writtenAgain:N0} records changed again, so the rule depends on something that changes");
    }
}
