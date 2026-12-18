using Pbar6.Core.Runs;

namespace Pbar6.Core.Execution.Steps;

public sealed class PhaseSteps(IEnumerable<IPhaseStep> steps)
{
    private readonly IReadOnlyDictionary<RunPhase, IPhaseStep> stepByPhase = steps.SelectMany(step => step.Phases.Select(phase => (Phase: phase, Step: step))).ToDictionary(entry => entry.Phase, entry => entry.Step);

    public IPhaseStep For(RunPhase phase) => stepByPhase[phase];
}
