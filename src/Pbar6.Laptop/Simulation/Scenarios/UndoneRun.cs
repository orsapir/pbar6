using Pbar6.Core.Values;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class UndoneRun : IScenario
{
    public string Name => "undo brings everything back";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        var run = (await world.RunToEnd(null, cancellation)).Run;
        await world.Storage.Control.StartUndo(run.Id, run.ScriptVersion, cancellation);
        await world.RunToEnd(null, cancellation);
        var problems = (from target in sample.StoredByTarget
                        from record in target.Value
                        where !JsonValues.AreSame(record.Value, world.Targets[target.Key].Find(record.Key)?.Fields)
                        select $"record {record.Key} in {target.Key} is not as before").ToList();
        return ScenarioResult.From(problems, "Every record is as before");
    }
}
