using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Formats;
using Pbar6.Core.Histories;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Rehearsing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;

namespace Pbar6.Core.Execution;

public sealed class RunOpener(AssembledScript assembled, TaskStorage storage, FieldInspector fields, RetryPolicy retry, ExecutionSettings settings, ILogger<RunOpener> logger)
{
    private readonly ReflowScript script = assembled.Script;

    private const int SampleRecords = 4_000;

    public async Task<RunInfo> OpenOrJoin(RunRequest request, CancellationToken cancellation)
    {
        if (request.KeepOldValues) OldValueCost.EnsureAllowed(settings.AllowUndo);
        await storage.Schema.EnsureReady(cancellation);
        var run = request.Name is null ? await FindToHelpOrFinish(request, cancellation) : await storage.Runs.FindByName(request.Name, cancellation);
        if (run is not null)
        {
            if (run.IsActive) return EnsureSameVersion(EnsureSameWishes(run, request));
            if (request.Name is not null) return EnsureSameWishes(run, request);
            if (run.State is RunState.NeedsDecision or RunState.Stopped && !request.StartNew) throw UnfinishedRun(run);
        }
        return await retry.Run(() => StartNewRun(request, cancellation), cancellation);
    }

    private async Task<RunInfo?> FindToHelpOrFinish(RunRequest request, CancellationToken cancellation) =>
        new ActiveRuns(await storage.Runs.FindActive(script.Name, cancellation)).FindToHelp(request) ?? await storage.Runs.FindNewest(script.Name, request.Window, cancellation);

    private async Task<RunInfo> StartNewRun(RunRequest request, CancellationToken cancellation)
    {
        request.EnsureHasDates();
        request.EnsureHoldsRecords();
        await fields.EnsureUsable(cancellation);
        var source = script.During(request.Window).Source;
        foreach (var target in script.Targets.OfType<ISendOnlyTarget>()) await target.EnsureUsable(cancellation);
        await RunSize.EnsureAccepted(request, source, settings, cancellation);
        var scope = request.FirstRecords is { } records ? await FindScopeOfFirst(source, records, cancellation) : KeyRange.Everything;
        var plan = await source.PlanRanges(scope, settings.RecordsPerChunk, cancellation);
        if (plan.RecordCount == 0) throw request.Window.IsEverything ? new UserDecisionNeededException("The source has no records. That usually means a wrong table name or connection.") : new NoRecordsInDatesException(request.Window);
        plan.EnsureCovers(scope);
        OldValueCost.EnsureAccepted(request, plan.RecordCount, script.Targets.Count(target => target is not ISendOnlyTarget));
        var formats = await LearnFormatsFromSamples(source, plan, cancellation);
        var runName = request.Name ?? $"{script.Name}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}";
        logger.LogInformation("Opening run {Run} with {Records} records in {Chunks} chunks, {Dates}. {Undo}", runName, plan.RecordCount, plan.Ranges.Count, request.Window, request.KeepOldValues ? "Old values are kept, so it can be undone" : "No old values are kept, so it can't be undone");
        return EnsureSameVersion(await storage.Runs.CreateOrJoinActive(new NewRun(runName, script.Name, script.Version, formats.ToJson(), scope, request.Window, plan, request.KeepOldValues, request.MayDelete), cancellation));
    }

    private async Task<KeyRange> FindScopeOfFirst(IRecordSource source, int records, CancellationToken cancellation)
    {
        var rest = KeyRange.Everything;
        for (var missing = records;;)
        {
            var page = await source.ReadNext(rest, settings.LimitFor(settings.RecordsPerBatch), cancellation);
            if (page.Count == 0) return KeyRange.Everything;
            var wanted = page.Where(script.Computation.Wants).ToList();
            if (wanted.Count >= missing) return new KeyRange(null, wanted[missing - 1].Position);
            missing -= wanted.Count;
            rest = rest with { AfterId = page[^1].Position };
        }
    }

    private async Task<FormatProfile> LearnFormatsFromSamples(IRecordSource source, SourcePlan plan, CancellationToken cancellation)
    {
        var teacher = new FormatTeacher(script);
        var recordsToRepeat = script.Computation.MostSampleRecords;
        await foreach (var sample in new SourceSampler(source, settings).ReadFromEverywhere(plan, SampleRecords, cancellation))
        {
            await EnsureSafeToRepeat(sample.Take(recordsToRepeat).ToList(), cancellation);
            recordsToRepeat = Math.Max(0, recordsToRepeat - sample.Count);
            await teacher.LearnFromStored(sample.Select(record => record.Id).ToList(), cancellation);
        }
        return await teacher.Finish(cancellation);
    }

    private async Task EnsureSafeToRepeat(IReadOnlyList<SourceRecord> sample, CancellationToken cancellation)
    {
        var unsafeIds = await script.Computation.FindIdsUnsafeToRepeat(sample, cancellation);
        if (unsafeIds.Count > 0)
            throw new UserDecisionNeededException($"""
                This script reads a field that it also changes, so doing a record twice would change it twice (for example record {unsafeIds[0]}).
                Compute the new value from another field, or select only records that are not done yet.
                """);
    }

    private RunInfo EnsureSameVersion(RunInfo run) => run.ScriptVersion == script.Version
        ? run
        : throw new UserDecisionNeededException($"Run {run.Name} is still working with another version of this script. Use 'update' to bring this version into it.");

    private static RunInfo EnsureSameWishes(RunInfo run, RunRequest request)
    {
        if (request.NamesRange && request.Window != run.Window) throw new UserDecisionNeededException($"Run {run.Name} works on other dates: {run.Window}. Wait until it has ended, or leave the dates out to help it.");
        if (request.KeepOldValues && !run.KeepsOldValues) throw new UserDecisionNeededException($"Run {run.Name} started without keeping old values, and that can't change any more. Leave '--{OldValueCost.KeepOption}' out to work on it.");
        return run;
    }

    private static UserDecisionNeededException UnfinishedRun(RunInfo run) => new($"""
        Run {run.Name} is not finished. {run.Reason}
        Use 'continue', 'update', 'retry'{(run.KeepsOldValues ? ", 'accept' or 'undo'" : " or 'accept'")}, or start over with 'run --new'.
        """);
}
