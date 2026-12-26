using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Structure;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage.RunStorage;

namespace Pbar6.Core.Execution;

public sealed class PhaseAdvancer(ReflowScript script, IRunRepository runs, IRunReports reports, IRunCleaner cleaner, TargetStructures structures, ExecutionSettings settings, ILogger<PhaseAdvancer> logger)
{
    private static readonly TimeSpan TimeBetweenWaitingMessages = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim advancing = new(1);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private TimeSpan nextWaitingMessage;

    public async Task<bool> TryAdvance(RunInfo run, CancellationToken cancellation)
    {
        if (!await advancing.WaitAsync(0, cancellation)) return false;
        try
        {
            var report = await reports.Create(run.Id, cancellation);
            if (report.WaitingChunks > 0 || report.Run.Phase != run.Phase || report.Run.State != RunState.Running) return false;
            if (FindNextPhase(run.Phase) is { } next) return await StartPhase(run, next, cancellation);
            return run.Phase == RunPhase.Undo
                ? await runs.TryComplete(run, RunState.Undone, null, cancellation)
                : await CompleteOrCheckAgain(run, report, cancellation);
        }
        finally
        {
            advancing.Release();
        }
    }

    private RunPhase? FindNextPhase(RunPhase current) => current switch
    {
        RunPhase.Work when script.MayAddRecords => RunPhase.SweepAfterWork,
        RunPhase.Work or RunPhase.SweepAfterWork => RunPhase.SecondPass,
        RunPhase.SecondPass when script.MayAddRecords => RunPhase.SweepAfterSecondPass,
        _ => null,
    };

    private async Task<bool> StartPhase(RunInfo run, RunPhase next, CancellationToken cancellation)
    {
        var structure = next == RunPhase.SecondPass ? (await structures.Read(cancellation)).Fingerprint : run.Structure;
        return await runs.TryStartPhase(run, next, await PlanRangesFor(run, next, cancellation), structure, cancellation);
    }

    private async Task<bool> CompleteOrCheckAgain(RunInfo run, RunReport report, CancellationToken cancellation)
    {
        var structure = await structures.Read(cancellation);
        if (structure.RunningChange is { } change)
        {
            SayWhyTheRunWaits(change);
            return false;
        }
        if (structure.Fingerprint != run.Structure)
        {
            logger.LogInformation("The target was restructured during the run, so every record is checked again in its new place");
            if (script.Targets.Any(target => target is ISourceBoundTarget)) await script.Source.ShowNewestRecords(cancellation);
            return await StartPhase(run, RunPhase.SecondPass, cancellation);
        }
        return report.OpenItems > 0
            ? await runs.TryComplete(run, RunState.NeedsDecision, $"{report.OpenItems:N0} records still need a decision.", cancellation)
            : await Pass(run, cancellation);
    }

    private async Task<bool> Pass(RunInfo run, CancellationToken cancellation)
    {
        if (!await runs.TryComplete(run, RunState.Passed, null, cancellation)) return false;
        if (!run.KeepsOldValues) await cleaner.DeleteTemporaryValues(run.Id, cancellation);
        return true;
    }

    private void SayWhyTheRunWaits(string change)
    {
        if (clock.Elapsed < nextWaitingMessage) return;
        nextWaitingMessage = clock.Elapsed + TimeBetweenWaitingMessages;
        logger.LogInformation("The run waits, because {Change}. After that, every record is checked again. You can stop this process and start 'run' again later", change);
    }

    private async Task<IReadOnlyList<KeyRange>> PlanRangesFor(RunInfo run, RunPhase phase, CancellationToken cancellation)
    {
        if (phase != RunPhase.SecondPass) return [KeyRange.Everything];
        var plan = await script.Source.PlanRanges(run.Scope, settings.RecordsPerSecondPassChunk, cancellation);
        plan.EnsureCovers(run.Scope);
        return plan.Ranges;
    }
}
