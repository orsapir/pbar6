using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Values;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class UndoneRun : IScenario
{
    public string Name => "undo brings everything back, when old values are kept";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        var run = (await world.RunToEnd(null, cancellation, keepOldValues: true)).Run;
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, cancellation);
        await world.RunToEnd(null, cancellation);
        var problems = (from target in sample.StoredByTarget
                        from record in target.Value
                        where !JsonValues.AreSame(record.Value, world.Targets[target.Key].Find(record.Key)?.Fields)
                        select $"record {record.Key} in {target.Key} is not as before").ToList();
        return ScenarioResult.From(problems, sample.Script.Targets.Any(target => target is ISendOnlyTarget) ? "Every stored record is as before. Messages can't be taken back" : "Every record is as before");
    }
}
