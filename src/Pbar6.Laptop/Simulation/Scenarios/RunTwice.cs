using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Runs;
using Pbar6.Core.Values;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class RunTwice : IScenario
{
    public string Name => "a second run changes nothing";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        await world.RunToEnd(null, cancellation);
        var before = Copy(world);
        var writtenAgain = (await world.RunToEnd(null, cancellation)).CountsOf(RunPhase.Work).Written;
        if (writtenAgain == 0) return new ScenarioResult(true, "The script can be repeated");
        var changed = Copy(world).Count(record => !JsonValues.AreSame(record.Value, before.GetValueOrDefault(record.Key)));
        return changed == 0 && sample.Script.Targets.Any(target => target is ISendOnlyTarget)
            ? new ScenarioResult(true, $"{writtenAgain:N0} messages were sent again with the same content, so consumers must accept a message twice")
            : new ScenarioResult(false, $"{Math.Max(changed, writtenAgain):N0} records changed again, so the rule depends on something that changes");
    }

    private static Dictionary<(string Target, string Id), JsonObject> Copy(SimulatedWorld world) =>
        (from target in world.Targets from id in target.Value.Ids select (Key: (target.Key, id), target.Value.Find(id)!.Value.Fields)).ToDictionary(record => record.Key, record => record.Fields);
}
