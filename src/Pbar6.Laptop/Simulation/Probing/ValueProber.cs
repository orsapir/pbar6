using Pbar6.Core.Checking;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;

namespace Pbar6.Laptop.Simulation.Probing;

public sealed class ValueProber
{
    private const string NothingChanges = "the same result as before";

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(10);

    public async Task<IReadOnlyList<ProbeFinding>> Probe(SimulationSample sample, CancellationToken cancellation)
    {
        var written = sample.Script.Targets.SelectMany(target => sample.Script.Computation.ListWrittenFields(target.Name)).ToHashSet();
        var usual = sample.Records.MaxBy(record => record.Fields.Count(field => field.Value is not null))!;
        var usualOutcome = await Describe(sample.Script, usual, cancellation);
        var findings = new List<ProbeFinding>();
        foreach (var (field, value) in usual.Fields.Where(field => !written.Contains(field.Key) && field.Value?.ToString() != usual.Id))
            foreach (var (name, oddValue) in OddValues.For(value))
            {
                var fields = (JsonObject)usual.Fields.DeepClone();
                fields[field] = oddValue?.DeepClone();
                var outcome = await Describe(sample.Script, usual with { Fields = fields }, cancellation);
                findings.Add(new ProbeFinding(field, name, outcome == usualOutcome ? NothingChanges : outcome));
            }
        return findings.GroupBy(finding => finding.Field).SelectMany(Shorten).ToList();
    }

    private static IEnumerable<ProbeFinding> Shorten(IGrouping<string, ProbeFinding> findings) =>
        findings.All(finding => finding.Outcome == NothingChanges) ? [new ProbeFinding(findings.Key, "any odd value", NothingChanges)] : findings;

    private static async Task<string> Describe(ReflowScript script, SourceRecord record, CancellationToken cancellation)
    {
        try
        {
            return (await script.Computation.Compute([record], cancellation).WaitAsync(LongestWait, cancellation)).Single() switch
            {
                FailedRecord failed => $"the record is put aside, because {failed.Reason}",
                WantedRecord wanted => string.Join(", ", wanted.FieldsByTarget.Values.First().Select(field => $"{field.Key} = {ValueMeaning.Show(field.Value)}")),
                _ => "the script filters it out",
            };
        }
        catch (Exception problem) when (RetryPolicy.IsTransient(problem))
        {
            return $"LOOK: a run would try it several times and then put the record aside, because {problem.Message}";
        }
    }
}
