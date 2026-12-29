using System.Diagnostics;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Schedules;

namespace Pbar6.Tool.Testing;

public sealed class ScheduleTest(ScheduleStore store, IRunRepository runs, IRunReports reports, TestWorker worker, ICommandOutput output)
{
    private const int StartsToSee = 2;

    private static readonly Rhythm EveryMinute = new(1, null, null, null);
    private static readonly TimeSpan Pace = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(6);
    private static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(75);

    public async Task<TestResult> Add(CancellationToken cancellation)
    {
        if (await Find(cancellation) is not { } known)
        {
            await store.Add(TestSteps.Script, null, EveryMinute, 1, Environment.UserName, cancellation);
            return new("Every minute, it does a run for the made-up records of the last hour. The pages show it under Schedules.");
        }
        if (!known.IsActive) await store.Resume(known, EveryMinute.FindNext(await store.ReadTime(cancellation)), cancellation);
        return new("There is one from an earlier test, and it goes on every minute.");
    }

    public async Task<TestResult> Watch(CancellationToken cancellation)
    {
        var last = (await Require(cancellation)).LastEndedAt;
        await worker.WorkWhile(async () =>
        {
            var patience = Stopwatch.StartNew();
            for (var starts = 0; starts < StartsToSee;)
            {
                if (patience.Elapsed > LongestWait) throw new UserDecisionNeededException($"It did not start by itself {StartsToSee} times in {LongestWait.TotalMinutes:N0} minutes.");
                await Task.Delay(Pace, cancellation);
                var schedule = await Require(cancellation);
                if (schedule.LastEndedAt == last) continue;
                last = schedule.LastEndedAt;
                if (schedule.LastState != ScheduleState.Succeeded) throw new UserDecisionNeededException($"It started, but it did not end well: {schedule.LastProblem ?? $"{schedule.LastState}"}");
                output.Show($"  {last!.Value.ToLocalTime():HH:mm:ss}  it started by itself, {await Describe(schedule.LastRun!, cancellation)}");
                starts++;
            }
        }, cancellation);
        return new("A schedule starts by itself. Each time it finds only the records that are new.");
    }

    public async Task<TestResult> Pause(CancellationToken cancellation)
    {
        var schedule = await Require(cancellation);
        await store.Pause(schedule.Id, cancellation);
        await worker.WorkWhile(async () =>
        {
            while (await Require(cancellation, mayBePaused: true) is { BusyUntil: not null }) await Task.Delay(Pace, cancellation);
            var last = (await Require(cancellation, mayBePaused: true)).LastEndedAt;
            output.Show($"  Paused. Now nothing may start for {QuietTime.TotalSeconds:N0} seconds");
            await Task.Delay(QuietTime, cancellation);
            if ((await Require(cancellation, mayBePaused: true)).LastEndedAt != last) throw new UserDecisionNeededException("It started once more, although it is paused.");
        }, cancellation);
        return new("Nothing started. It stays paused until somebody resumes it.");
    }

    private async Task<Schedule?> Find(CancellationToken cancellation) => (await store.ReadAll(cancellation)).FirstOrDefault(schedule => schedule.Script == TestSteps.Script);

    private async Task<Schedule> Require(CancellationToken cancellation, bool mayBePaused = false) =>
        await Find(cancellation) is { } schedule && (schedule.IsActive || mayBePaused) ? schedule : throw new UserDecisionNeededException("There is no active schedule of this test. Do step 7 first.");

    private async Task<string> Describe(string run, CancellationToken cancellation)
    {
        if (await runs.FindByName(run, cancellation) is not { } found) return "and found no records";
        var work = (await reports.Create(found.Id, cancellation)).CountsOf(RunPhase.Work);
        return $"read {work.Read} records and wrote {work.Written}";
    }
}
