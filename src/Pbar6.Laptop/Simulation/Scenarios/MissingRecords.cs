using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Runs;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class MissingRecords : IScenario
{
    private const int EveryNth = 10;

    public string Name => "records that are missing in the target are reported or added";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        if (sample.Script.Targets.All(target => target is ISourceBoundTarget or ISendOnlyTarget)) return new ScenarioResult(true, "Not needed, because no target can miss a record");
        await using var world = new SimulatedWorld(sample);
        var removed = sample.Records.Where((_, position) => position % EveryNth == 0).Select(record => record.Id).ToList();
        foreach (var target in sample.Script.Targets.Where(target => target is not ISourceBoundTarget and not ISendOnlyTarget))
            foreach (var id in removed) world.Targets[target.Name].Remove(id);
        var work = (await world.RunToEnd(null, cancellation)).CountsOf(RunPhase.Work);
        return ScenarioResult.From(await OutcomeVerifier.FindProblems(world, sample, cancellation, removed, removed), $"{removed.Count:N0} were taken away, {work.Missing:N0} were reported, {(sample.Script.MayAddRecords ? "the others were added" : "none was added")}");
    }
}
