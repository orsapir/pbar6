using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Scripts;

namespace Pbar6.Laptop.Simulation.Scenarios;

public sealed class LiveChanges : IScenario
{
    private const int MostChanges = 40;

    public string Name => "records that change during the run end with the newest values";

    public async Task<ScenarioResult> Play(SimulationSample sample, CancellationToken cancellation)
    {
        await using var world = new SimulatedWorld(sample);
        var traffic = new MadeUpTraffic(world, sample);
        var report = await world.RunToEnd(traffic, cancellation);
        var reportedIds = report.FirstItems.Where(item => item.State == AttentionState.Open).Select(item => item.RecordId).Where(traffic.ChangedIds.Contains).ToHashSet();
        var silentProblems = (await OutcomeVerifier.FindProblems(world, sample, cancellation, traffic.ChangedIds)).Where(problem => !reportedIds.Any(id => problem.Contains($"record {id} "))).ToList();
        var details = $"{traffic.ChangedIds.Count:N0} records changed while the run worked{(sample.Script.Mode == WriteMode.InsertMissing ? ". The ones that were there already stay as they are, because the script only adds missing records" : "")}";
        return ScenarioResult.From(silentProblems, reportedIds.Count == 0 ? details : $"{details}. {reportedIds.Count:N0} of them need a person, and 'retry' does them again");
    }

    private sealed class MadeUpTraffic(SimulatedWorld world, SimulationSample sample) : IExecutionObserver
    {
        private readonly Random random = new(2);
        private readonly Lock synchronization = new();

        public HashSet<string> ChangedIds { get; } = [];

        public Task Reached(ExecutionPoint point)
        {
            lock (synchronization)
                if (point is ExecutionPoint.RecordsRead or ExecutionPoint.BeforeWrite && ChangedIds.Count < Math.Min(MostChanges, sample.Records.Count / 5)) ChangeOneRecord();
            return Task.CompletedTask;
        }

        private void ChangeOneRecord()
        {
            var record = sample.Records[random.Next(sample.Records.Count)];
            if (ChangedIds.Contains(record.Id) || world.Source.Find(record.Id) is not { } current) return;
            var written = sample.Script.Targets.SelectMany(target => sample.Script.Computation.ListWrittenFields(target.Name)).ToHashSet();
            var other = sample.Records[random.Next(sample.Records.Count)];
            foreach (var (field, value) in other.Fields)
                if (!written.Contains(field) && value?.ToString() != other.Id) current.Fields[field] = value?.DeepClone();
            if (world.Source.TryPut(record.Id, current.Fields, current.Version)) ChangedIds.Add(record.Id);
        }
    }
}
