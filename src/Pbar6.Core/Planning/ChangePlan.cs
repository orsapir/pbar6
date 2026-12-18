using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Planning;

public sealed class ChangePlan(IEnumerable<string> targets)
{
    private readonly Dictionary<string, List<RecordChange>> changesByTarget = targets.ToDictionary(target => target, _ => new List<RecordChange>());
    private readonly Dictionary<string, RecordDecision> decisions = [];
    private readonly List<RecordHistory> histories = [];

    public IReadOnlyDictionary<string, RecordDecision> Decisions => decisions;

    public IReadOnlyList<RecordHistory> Histories => histories;

    public IReadOnlyList<RecordChange> ChangesFor(string target) => changesByTarget[target];

    public void Decide(string id, RecordDecision decision) => decisions[id] = decision;

    public void AddChange(string target, RecordChange change, RecordHistory? history)
    {
        changesByTarget[target].Add(change);
        if (history is not null) histories.Add(history);
    }
}
