using Pbar6.Core.Planning;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed class BatchLedger(RecordBatch batch)
{
    private readonly List<AttentionItem> attention = [];
    private Dictionary<string, SourceRecord> open = batch.Records.ToDictionary(record => record.Id);
    private RecordCounts counts = new(Read: batch.Ids.Count, GoneFromSource: batch.GoneFromSource);

    public bool HasOpenRecords => open.Count > 0;

    public IReadOnlyList<string> OpenIds => open.Keys.ToList();

    public void ReplaceOpenRecords(IReadOnlyList<SourceRecord> current)
    {
        counts += new RecordCounts(GoneFromSource: open.Count - current.Count);
        open = current.ToDictionary(record => record.Id);
    }

    public void PutAside(string id, string reason)
    {
        if (!open.Remove(id)) return;
        attention.Add(new AttentionItem(id, reason));
        counts += new RecordCounts(PutAside: 1);
    }

    public void Settle(string id, RecordDecision decision)
    {
        if (!open.Remove(id)) return;
        if (decision.MissingInTarget is { } target)
        {
            attention.Add(new AttentionItem(id, $"{target} does not have this record, and the script may not add it", AttentionState.OnlyReported));
            counts += new RecordCounts(Missing: 1);
            return;
        }
        counts += decision.Verdict switch
        {
            Verdict.AlreadyRight => new RecordCounts(AlreadyRight: 1),
            Verdict.Filtered => new RecordCounts(Filtered: 1),
            _ => new RecordCounts(Written: 1),
        };
    }

    public StepProgress ToProgress()
    {
        var unsolved = attention.Where(item => item.State == AttentionState.Open).Select(item => item.RecordId).ToHashSet();
        return new StepProgress(batch.ReachedPosition, counts, attention, batch.Ids.Where(id => !unsolved.Contains(id)).ToList());
    }
}
