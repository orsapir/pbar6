using Pbar6.Core.Planning;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Rehearsing;

public sealed class RehearsalReport(long sourceRecords, int tasksOfRun)
{
    private readonly Dictionary<Verdict, long> countByVerdict = [];
    private readonly Dictionary<string, long> missingByTarget = [];
    private readonly Dictionary<string, FailureSummary> failures = [];
    private readonly Dictionary<(string Target, string Field), FieldSummary> fields = [];

    public long SourceRecords => sourceRecords;

    public int TasksOfRun => tasksOfRun;

    public long Records => countByVerdict.Values.Sum();

    public IReadOnlyDictionary<string, long> MissingByTarget => missingByTarget;

    public IEnumerable<FailureSummary> Failures => failures.Values.OrderByDescending(failure => failure.Count);

    public IEnumerable<FieldSummary> Fields => fields.Values;

    public long CountOf(Verdict verdict) => countByVerdict.GetValueOrDefault(verdict);

    public void Add(string id, RecordDecision decision)
    {
        countByVerdict[decision.Verdict] = CountOf(decision.Verdict) + 1;
        if (decision.MissingInTarget is { } target) missingByTarget[target] = missingByTarget.GetValueOrDefault(target) + 1;
        if (decision.FailureReason is { } reason) AddFailure(id, reason);
    }

    public void Add(string target, RecordChange change)
    {
        foreach (var (name, value) in change.NewValues)
        {
            if (!fields.TryGetValue((target, name), out var summary)) fields[(target, name)] = summary = new FieldSummary(target, name);
            summary.Add(change.Id, change.Seen?.Fields[name], value);
        }
    }

    private void AddFailure(string id, string reason)
    {
        var kind = FailureSummary.FindKind(reason, id);
        if (!failures.TryGetValue(kind, out var failure)) failures[kind] = failure = new FailureSummary(id, reason);
        failure.Count++;
    }
}
