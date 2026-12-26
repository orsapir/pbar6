namespace Pbar6.Core.Runs.Progress;

public sealed record StepProgress(string ReachedId, RecordCounts Counts, IReadOnlyList<AttentionItem> Attention, IReadOnlyCollection<string> SolvedIds)
{
    public bool SolvesOnlyOpenItems { get; init; }

    public AttentionItem? LastOpenItem => Attention.LastOrDefault(item => item.State == AttentionState.Open);
}
