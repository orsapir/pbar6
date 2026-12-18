namespace Pbar6.Core.Runs.Progress;

public sealed record StepProgress(string ReachedId, RecordCounts Counts, IReadOnlyList<AttentionItem> Attention, IReadOnlyCollection<string> SolvedIds)
{
    public AttentionItem? LastOpenItem => Attention.LastOrDefault(item => item.State == AttentionState.Open);
}
