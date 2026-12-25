using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;

namespace Pbar6.Core.Storage.RunStorage;

public interface IRunRepository
{
    Task<RunInfo?> FindByName(string name, CancellationToken cancellation);

    Task<RunInfo?> FindNewest(string scriptName, CancellationToken cancellation);

    Task<RunInfo?> FindNewest(string scriptName, TimeWindow overlapping, CancellationToken cancellation);

    Task<IReadOnlyList<RunInfo>> FindActive(string scriptName, CancellationToken cancellation);

    Task<bool> HasPassed(string scriptName, string scriptVersion, CancellationToken cancellation);

    Task<bool> HasPassedWithChanges(string scriptName, string scriptVersion, CancellationToken cancellation);

    Task<RunInfo> Get(long runId, CancellationToken cancellation);

    Task<RunInfo> CreateOrJoinActive(NewRun run, CancellationToken cancellation);

    Task<bool> TryStartPhase(RunInfo run, RunPhase next, IReadOnlyList<KeyRange> ranges, string? structure, CancellationToken cancellation);

    Task<bool> TryComplete(RunInfo run, RunState finalState, string? reason, CancellationToken cancellation);

    Task Stop(long runId, string reason, CancellationToken cancellation);
}
