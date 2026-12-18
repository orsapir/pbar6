namespace Pbar6.Core.Execution.Steps.Batches;

public sealed record WriteRound(IReadOnlySet<string> WrittenIds, IReadOnlyDictionary<string, string> RefusalReasons, bool DatabaseWasBusy);
