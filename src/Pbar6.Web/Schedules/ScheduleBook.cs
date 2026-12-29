using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Hosting;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Places;
using Pbar6.Web.Schedules.Contracts;
using Pbar6.Web.Schedules.Storage;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Schedules;

public sealed class ScheduleBook(ScheduleStores stores, PlaceCatalog places, ScriptLibrary scripts, RunReader runs, WebSettings settings, ILogger<ScheduleBook> logger)
{
    private const int MostHours = 24 * 366;

    public async Task<IReadOnlyList<ScheduleView>> ReadAll(string place, CancellationToken cancellation)
    {
        var store = stores.Open(place);
        var schedules = await store.ReadAll(cancellation);
        if (schedules.Count == 0) return [];
        var now = await store.ReadTime(cancellation);
        var idByName = (await runs.ReadNewest(place, cancellation)).ToDictionary(run => run.Name, run => run.Id);
        return schedules.Select(schedule => new ScheduleView(
            schedule.Id, schedule.Script, schedule.Variant, schedule.Rhythm, schedule.LastHours, schedule.IsActive, schedule.CreatedBy, schedule.NextAt, schedule.TryAt, schedule.BusyUntil > now,
            FindRun(idByName, schedule, schedule.BusyUntil > now), schedule.LastEndedAt, schedule.LastState, schedule.LastProblem)).ToList();
    }

    public async Task<long> Add(string place, ScheduleRequest request, string person, CancellationToken cancellation)
    {
        var script = scripts.Read(request.Script);
        var changesData = script.Kind == ScriptKind.Reflow;
        var compares = script.Kind == ScriptKind.Check;
        EnsureMayChange(place);
        request.Rhythm.EnsureRight();
        if (!string.IsNullOrEmpty(request.Variant) && !script.Variants.Contains(request.Variant)) throw new UserDecisionNeededException($"{script.Name} has no variant '{request.Variant}'.");
        if (request.LastHours is < 1 or > MostHours) throw new UserDecisionNeededException("Choose between 1 hour and 1 year.");
        if (request.LastHours is not null && script.Kind == ScriptKind.Store) throw new UserDecisionNeededException($"{script.Name} copies what is new, so it needs no dates.");
        if (compares && request.LastHours is null != request.Everything) throw new UserDecisionNeededException("A comparison always needs one time range. Choose which records, such as the last 24 hours, or everything.");
        if (changesData && !script.HasDates) throw new UserDecisionNeededException($"{script.Name} does not say which field holds the date. Add .DateField(row => row.SomeDate) to the script.");
        if (changesData && request.LastHours is null) throw new UserDecisionNeededException("A run always needs dates. Choose which records, such as the last 24 hours.");
        places.EnsureAnswered(place, changesData, mayDelete: false, request.Answers);
        var id = await stores.Open(place).Add(script.Name, string.IsNullOrEmpty(request.Variant) ? null : request.Variant, request.Rhythm, request.LastHours, person, cancellation);
        logger.LogInformation("{Person} added schedule {Schedule} for {Script} on {Place}", person, id, script.Name, place);
        return id;
    }

    public async Task Pause(string place, long id, string person, CancellationToken cancellation)
    {
        EnsureMayChange(place);
        await stores.Open(place).Pause(id, cancellation);
        logger.LogInformation("{Person} paused schedule {Schedule} on {Place}", person, id, place);
    }

    public async Task Resume(string place, long id, IReadOnlyList<string>? answers, string person, CancellationToken cancellation)
    {
        EnsureMayChange(place);
        var store = stores.Open(place);
        var schedule = (await store.ReadAll(cancellation)).FirstOrDefault(schedule => schedule.Id == id) ?? throw new UserDecisionNeededException("This schedule was deleted.");
        places.EnsureAnswered(place, scripts.Read(schedule.Script).Kind == ScriptKind.Reflow, mayDelete: false, answers);
        var now = await store.ReadTime(cancellation);
        await store.Resume(schedule, schedule.LastHours is null && schedule.NextAt <= now ? schedule.Rhythm.FindNext(schedule.Rhythm.FindNewest(schedule.NextAt, now)) : schedule.NextAt, cancellation);
        logger.LogInformation("{Person} resumed schedule {Schedule} on {Place}", person, id, place);
    }

    public async Task Delete(string place, long id, IReadOnlyList<string>? answers, string person, CancellationToken cancellation)
    {
        EnsureMayChange(place);
        places.EnsureAnswered(place, changesData: true, mayDelete: false, answers);
        await stores.Open(place).Delete(id, cancellation);
        logger.LogInformation("{Person} deleted schedule {Schedule} on {Place}", person, id, place);
    }

    private static long? FindRun(Dictionary<string, long> idByName, Schedule schedule, bool isWorking) =>
        isWorking && idByName.TryGetValue(schedule.RunName, out var current) ? current : schedule.LastRun is { } last && idByName.TryGetValue(last, out var id) ? id : null;

    private void EnsureMayChange(string place)
    {
        if (places.IsProduction(place) && !settings.MayChangeProduction) throw new UserDecisionNeededException($"This UI may only look at {place}, because it is production. Whoever deploys the UI can allow changes there.");
    }
}
