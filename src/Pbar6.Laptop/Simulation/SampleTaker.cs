using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Rehearsing;
using Pbar6.Core.Scripts;

namespace Pbar6.Laptop.Simulation;

public sealed class SampleTaker(AssembledScript assembled, ExecutionSettings settings, TimeWindow window)
{
    public Task EnsureCanLook(CancellationToken cancellation) => RunSize.EnsureCanLook(assembled.Script.Source, window, settings, cancellation);

    public async Task<SimulationSample> Take(int records, CancellationToken cancellation)
    {
        var script = assembled.Script;
        var plan = await script.Source.PlanRanges(KeyRange.Everything, settings.RecordsPerChunk, cancellation);
        var sample = new List<SourceRecord>();
        var mostRecords = Math.Min(records, script.Computation.MostSampleRecords);
        await foreach (var page in new SourceSampler(script.Source, settings).ReadFromEverywhere(plan, mostRecords, cancellation)) sample.AddRange(page);
        if (sample.Count == 0) throw new UserDecisionNeededException("The source has no records, so there is nothing to simulate with.");

        var stored = new Dictionary<string, IReadOnlyDictionary<string, JsonObject>>();
        foreach (var target in script.Targets)
            stored[target.Name] = (await target.ReadByIds(sample.Select(record => record.Id).ToList(), FieldSelection.WholeRecord, cancellation)).ToDictionary(record => record.Key, record => record.Value.Fields);
        var examples = new Dictionary<string, IReadOnlyList<JsonObject>>();
        foreach (var target in script.Targets.OfType<ISendOnlyTarget>()) examples[target.Name] = await target.ReadExamples(cancellation);
        return new SimulationSample(script, sample, stored, examples);
    }
}
