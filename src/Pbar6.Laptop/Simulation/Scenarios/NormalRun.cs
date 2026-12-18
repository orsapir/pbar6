using Pbar6.Core.Runs;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class NormalRun : IScenario
{
    public string Name => "a normal run writes only the fields of the script";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        var work = (await world.RunToEnd(null, cancellation)).CountsOf(RunPhase.Work);
        return ScenarioResult.From(await OutcomeVerifier.FindProblems(world, sample, cancellation), $"{work.Written:N0} written, {work.AlreadyRight:N0} already right, {work.Filtered:N0} filtered, {work.Missing:N0} missing in the target, {work.PutAside:N0} failed");
    }
}
