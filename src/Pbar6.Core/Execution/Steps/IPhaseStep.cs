using Pbar6.Core.Runs;
using Pbar6.Core.Runs.Progress;

namespace Pbar6.Core.Execution.Steps;

public interface IPhaseStep
{
    IReadOnlyList<RunPhase> Phases { get; }

    Task<StepProgress?> Execute(Chunk chunk, int records, CancellationToken cancellation);

    Task<StepProgress?> SkipDangerousRecord(Chunk chunk, CancellationToken cancellation);
}
