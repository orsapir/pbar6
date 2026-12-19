namespace Pbar6.Core.Runs.Progress;

public sealed record AttentionItem(string RecordId, string Reason, AttentionState State = AttentionState.Open, string? AcceptedBy = null, string? Comment = null, bool KeepsEarlierReason = false);
