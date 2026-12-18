using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Runs;

public sealed record RunReport(
    RunInfo Run,
    IReadOnlyDictionary<RunPhase, RecordCounts> CountsByPhase,
    long WaitingChunks,
    long FinishedChunks,
    long OpenItems,
    IReadOnlyList<AttentionItem> FirstItems,
    int LiveProcesses)
{
    public long RecordsRead => CountsByPhase.Values.Sum(counts => counts.Read);

    public RecordCounts CountsOf(RunPhase phase) => CountsByPhase.GetValueOrDefault(phase, RecordCounts.None);
}
