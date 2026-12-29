using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Execution.Steps;
using Pbar6.Core.Execution.Tuning;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Execution.Workers;

public sealed class ChunkProcessor(
    WorkerIdentity identity,
    IChunkQueue queue,
    LeaseHolder leases,
    PhaseSteps steps,
    TargetStructures structures,
    BatchGate gate,
    SpeedLimiter speedLimiter,
    WorkMeter work,
    FailureBrake failureBrake,
    RunSignal signal,
    RetryPolicy retry,
    IExecutionObserver observer,
    ExecutionSettings settings)
{
    public async Task Process(Chunk chunk, CancellationToken cancellation)
    {
        await observer.Reached(ExecutionPoint.ChunkClaimed);
        leases.EnsureHeld(chunk);
        structures.ForgetWhatWasRead();
        var caution = new CarefulMode(settings, await retry.Run(() => queue.ReadStarts(chunk, cancellation), cancellation) + 1);
        var startIsCounted = false;

        while (signal.MayContinue)
        {
            StepProgress? progress;
            using (caution.IsActive ? await gate.EnterAlone(cancellation) : await gate.EnterShared(cancellation))
            {
                if (!signal.MayContinue) return;
                try
                {
                    if (!startIsCounted) await retry.Run(() => queue.CountStart(chunk, cancellation), cancellation);
                    startIsCounted = true;
                    progress = await ProcessNextBatch(chunk, caution, cancellation);
                }
                catch (Exception problem) when (problem is not ChunkLostException)
                {
                    signal.RequestStop();
                    throw;
                }
            }
            if (progress is null) return;
            chunk = chunk with { ReachedId = progress.ReachedId };
            work.Add(progress.Counts.Read);
            await speedLimiter.WaitFor(progress.Counts.Read, cancellation);
        }
    }

    private async Task<StepProgress?> ProcessNextBatch(Chunk chunk, CarefulMode caution, CancellationToken cancellation)
    {
        leases.EnsureHeld(chunk);
        var step = steps.For(chunk.Phase);
        var progress = await retry.Run(
            () => caution.NextRecordIsDangerous ? step.SkipDangerousRecord(chunk, cancellation) : step.Execute(chunk, caution.RecordsPerBatch, cancellation),
            cancellation);
        await observer.Reached(ExecutionPoint.StepDone);

        if (progress is null)
        {
            await retry.Run(() => queue.Complete(chunk, identity.Name, cancellation), cancellation);
            leases.Release(chunk);
            return null;
        }

        caution.StepSucceeded();
        var runGoesOn = await retry.Run(() => queue.SaveProgress(chunk, progress, caution.StartsToRemember, cancellation), cancellation);
        if (!runGoesOn) signal.RequestStop();
        await observer.Reached(ExecutionPoint.ProgressSaved);
        await failureBrake.StopRunWhenScriptIsProbablyWrong(chunk.RunId, progress, cancellation);
        return progress;
    }
}
