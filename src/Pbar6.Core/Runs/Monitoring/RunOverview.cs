using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Runs.Monitoring;

public sealed record RunOverview(
    RunInfo Run,
    DateTimeOffset StartedAt,
    DateTimeOffset? LastChunkAt,
    IReadOnlyDictionary<RunPhase, RecordCounts> CountsByPhase,
    long OpenItems,
    int LiveProcesses);
