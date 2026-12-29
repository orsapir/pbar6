using Pbar6.Core.Records.Reading;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Hosting;
using Pbar6.Web.Jobs.Running;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Scripts;
using Pbar6.Web.Schedules.Storage;

namespace Pbar6.Web.Schedules;

public sealed class ScheduleWorker(ScheduleStores stores, RunReader runs, ScriptCatalog scripts, ScriptLibrary library, JobRunner runner, WebSettings settings, ILogger<ScheduleWorker> logger)
{
    private const int MostProblemLines = 12;

    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PauseAfterCrash = TimeSpan.FromMinutes(1);

    public async Task<bool> WorkOnNext(string place, CancellationToken cancellation)
    {
        var store = stores.Open(place);
        var schedules = (await store.ReadAll(cancellation)).Where(schedule => settings.OnlyScript is null || schedule.Script == settings.OnlyScript).ToList();
        if (schedules.Count == 0) return false;
        var now = await store.ReadTime(cancellation);
        foreach (var schedule in schedules.Where(schedule => schedule.IsActive && schedule.TryAt <= now && schedule.IsFreeAt(now)).OrderBy(schedule => schedule.TryAt))
        {
            if (library.ReadAll().All(script => script.Name != schedule.Script)) continue;
            var planned = schedule with { PlannedAt = schedule.PlannedAt ?? schedule.Rhythm.FindNewest(schedule.NextAt, now) };
            if (await MustWait(place, planned, cancellation) || !await store.TryClaim(planned, planned.PlannedAt!.Value, Lease, cancellation)) continue;
            await Work(store, place, planned, cancellation);
            return true;
        }
        return false;
    }

    private async Task<bool> MustWait(string place, Schedule schedule, CancellationToken cancellation) =>
        (await runs.ReadNewest(place, cancellation)).Any(run => run.ScriptName == schedule.ScriptName && run.Name != schedule.RunName && (run.State is RunState.Running or RunState.ChangingVersion) && new TimeWindow(run.From, run.Until).Overlaps(schedule.Window));

    private async Task Work(ScheduleStore store, string place, Schedule schedule, CancellationToken cancellation)
    {
        logger.LogInformation("Starting {Script} on {Place} for the schedule of {Person}", schedule.ScriptName, place, schedule.CreatedBy);
        var problems = new Queue<string>();
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var renewing = KeepClaim(store, schedule.Id, ended.Token);
        var program = new JobProgram(scripts.Get(schedule.Script).ProjectPath, Describe(schedule), place) { LogFormat = LoggingSettings.JsonFormat };
        var exitCode = await runner.Run(program, (text, isProblem) =>
        {
            var line = ProgramLogLine.Read(text, isProblem);
            line.WriteTo(logger, schedule.RunName);
            if (!isProblem) return;
            lock (problems)
            {
                problems.Enqueue(line.Message);
                if (problems.Count > MostProblemLines) problems.Dequeue();
            }
        }, cancellation);
        await ended.CancelAsync();
        await renewing;
        if (cancellation.IsCancellationRequested) await store.Release(schedule.Id, CancellationToken.None);
        else await End(store, schedule, exitCode, string.Join('\n', problems));
    }

    private static async Task End(ScheduleStore store, Schedule schedule, int exitCode, string problem)
    {
        var state = ToState(exitCode);
        var hasCrashed = state == ScheduleState.Failed && exitCode is not (ExitCode.Problem or ExitCode.Refused);
        var next = state == ScheduleState.Failed ? schedule.NextAt : schedule.Rhythm.FindNext(schedule.PlannedAt!.Value);
        var tryAt = state == ScheduleState.Failed ? await store.ReadTime(CancellationToken.None) + (hasCrashed ? PauseAfterCrash : PauseAfterFailure) : next;
        if (hasCrashed) problem = $"Its process ended suddenly with exit code {exitCode}, perhaps because its memory was not enough. Nothing is lost.\n{problem}".Trim();
        await store.End(schedule, state, problem.Length == 0 ? null : problem, next, tryAt, CancellationToken.None);
    }

    private async Task KeepClaim(ScheduleStore store, long id, CancellationToken ended)
    {
        while (!ended.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(Lease / 4, ended);
                await store.Renew(id, Lease, ended);
            }
            catch (OperationCanceledException) when (ended.IsCancellationRequested)
            {
                return;
            }
            catch (Exception problem)
            {
                logger.LogWarning("The claim on schedule {Schedule} could not be renewed: {Problem}", id, problem.Message);
            }
        }
    }

    private IReadOnlyList<string> Describe(Schedule schedule)
    {
        string[] variant = schedule.Variant is null ? [] : ["--variant", schedule.Variant];
        return library.Read(schedule.Script).Kind switch
        {
            ScriptKind.Check => ["check", $"--{RunSize.AcceptOption}", .. schedule.LastHours is null ? [$"--{CheckDates.EverythingOption}"] : DescribeDates(schedule), .. variant],
            ScriptKind.Store => ["capture", "--once"],
            _ => ["run", "--name", schedule.RunName, $"--{RunSize.AcceptOption}", .. DescribeDates(schedule), .. variant],
        };
    }

    private static IEnumerable<string> DescribeDates(Schedule schedule) => schedule.Window is { From: { } from, Until: { } until }
        ? ["--from", $"{from.ToUnixTimeMilliseconds()}", "--until", $"{until.ToUnixTimeMilliseconds()}"]
        : [];

    private static ScheduleState ToState(int exitCode) => exitCode switch
    {
        ExitCode.Success => ScheduleState.Succeeded,
        ExitCode.NeedsDecision => ScheduleState.NeedsDecision,
        ExitCode.Stopped => ScheduleState.Stopped,
        _ => ScheduleState.Failed,
    };
}
