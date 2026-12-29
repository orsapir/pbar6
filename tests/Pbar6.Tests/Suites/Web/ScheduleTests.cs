using System.Net;
using Pbar6.Core.Problems;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Web;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Schedules;
using Pbar6.Web.Schedules.Storage;

namespace Pbar6.Tests.Suites.Web;

public static class ScheduleTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);
    private static readonly DayOfWeek[] EveryDay = Enum.GetValues<DayOfWeek>();

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a schedule finds its next time, also when the clock changes", NextTimeIsFound),
        new("a nightly schedule leaves no hour out when the clock changes", NoHourIsLeftOut),
        new("a schedule that was late covers everything it missed at once", MissedTimesAreCovered),
        new("only one worker starts a schedule, and another takes over when it dies", OneWorkerStarts),
        new("a failed start is tried again with the same dates, and a good one moves on", FailuresAreTriedAgain),
        new("a schedule that makes no sense is refused", WrongSchedulesAreRefused),
        new("the pages add, pause, resume and delete a schedule", PagesManageSchedules),
    ];

    private static Task NextTimeIsFound()
    {
        var start = At("2026-12-18T10:00:00Z");
        Expect.Equal(At("2026-12-18T10:15:00Z"), Every(15).FindNext(start), "15 minutes later");
        var nightly = new Rhythm(null, "02:30", EveryDay, "UTC");
        Expect.Equal(At("2026-12-19T02:30:00Z"), nightly.FindNext(start), "next night");
        Expect.Equal(At("2026-12-19T02:30:00Z"), nightly.FindNext(At("2026-12-19T02:29:59Z")), "just before");
        Expect.Equal(At("2026-12-20T02:30:00Z"), nightly.FindNext(At("2026-12-19T02:30:00Z")), "exactly then");
        Expect.Equal(At("2026-12-21T02:30:00Z"), (nightly with { Days = [DayOfWeek.Monday] }).FindNext(start), "next Monday");
        var zone = CreateZoneWithSummerTime();
        Expect.Equal(At("2026-03-28T00:30:00Z"), nightly.FindNextDay(At("2026-03-27T12:00:00Z"), zone), "night before the change, two hours ahead of UTC");
        Expect.Equal(At("2026-03-29T00:00:00Z"), nightly.FindNextDay(At("2026-03-28T12:00:00Z"), zone), "a time that does not exist moves to the first one that does");
        Expect.Equal(At("2026-03-29T23:30:00Z"), nightly.FindNextDay(At("2026-03-29T12:00:00Z"), zone), "night after the change, three hours ahead of UTC");
        return Task.CompletedTask;
    }

    private static Task NoHourIsLeftOut()
    {
        foreach (var (time, hours) in new[] { ("02:00", 24), ("12:00", 24), ("01:30", 48) })
        {
            var rhythm = new Rhythm(null, time, EveryDay, OperatingSystem.IsWindows() ? "Israel Standard Time" : "Asia/Jerusalem");
            var planned = At("2026-01-01T12:00:00Z");
            for (var night = 0; night < 400; night++)
            {
                var next = rhythm.FindNext(planned);
                Expect.That(rhythm.GoBack(next, hours) <= planned, $"the run at {next:O} to begin where the one at {planned:O} ended, but it begins at {rhythm.GoBack(next, hours):O}");
                planned = next;
            }
        }
        return Task.CompletedTask;
    }

    private static Task MissedTimesAreCovered()
    {
        Expect.Equal(At("2026-12-18T12:00:00Z"), Every(60).FindNewest(At("2026-12-18T09:00:00Z"), At("2026-12-18T12:59:00Z")), "newest hour that was missed");
        Expect.Equal(At("2026-12-18T09:00:00Z"), Every(60).FindNewest(At("2026-12-18T09:00:00Z"), At("2026-12-18T09:00:00Z")), "nothing was missed");
        var nightly = new Rhythm(null, "02:00", EveryDay, "UTC");
        Expect.Equal(At("2026-12-18T02:00:00Z"), nightly.FindNewest(At("2026-12-15T02:00:00Z"), At("2026-12-18T20:00:00Z")), "newest night that was missed");
        return Task.CompletedTask;
    }

    private static async Task OneWorkerStarts()
    {
        await using var world = await TestWorld.Create(5);
        var store = new ScheduleStore(world.OrderDatabase);
        Expect.Equal(0, (await store.ReadAll(CancellationToken.None)).Count, "schedules before the table exists");
        var schedule = await Add(store);
        var planned = schedule.NextAt;
        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => store.TryClaim(schedule, planned, Lease, CancellationToken.None)));
        Expect.Equal(1, claims.Count(isClaimed => isClaimed), "workers that may start it");
        await store.Release(schedule.Id, CancellationToken.None);
        Expect.That(await store.TryClaim(schedule, planned.AddHours(5), TimeSpan.FromMilliseconds(1), CancellationToken.None), "another worker to take over");
        var taken = (await store.ReadAll(CancellationToken.None)).Single();
        Expect.Equal(planned, taken.PlannedAt!.Value, "end of the dates after the takeover");
        await Task.Delay(20);
        Expect.That(await store.TryClaim(schedule, planned, Lease, CancellationToken.None), "a claim to end when its worker is gone");
        await store.Release(schedule.Id, CancellationToken.None);
        await store.Pause(schedule.Id, CancellationToken.None);
        Expect.That(!await store.TryClaim(schedule, planned, Lease, CancellationToken.None), "a paused schedule not to start");
    }

    private static async Task FailuresAreTriedAgain()
    {
        await using var world = await TestWorld.Create(5);
        var store = new ScheduleStore(world.OrderDatabase);
        var schedule = await Add(store);
        var planned = schedule with { PlannedAt = schedule.NextAt.AddHours(2) };
        await store.TryClaim(planned, planned.PlannedAt.Value, Lease, CancellationToken.None);
        await store.End(planned, ScheduleState.Failed, "the database is away", planned.NextAt, planned.NextAt.AddMinutes(10), CancellationToken.None);
        var failed = (await store.ReadAll(CancellationToken.None)).Single();
        Expect.Equal((planned.NextAt, planned.NextAt.AddMinutes(10), planned.PlannedAt, "the database is away"), (failed.NextAt, failed.TryAt, failed.PlannedAt, failed.LastProblem!), "time, next try, dates and reason");
        Expect.Equal(planned.RunName, failed.RunName, "name of the run in the next try");
        await store.End(failed, ScheduleState.Succeeded, null, planned.PlannedAt.Value.AddHours(1), planned.PlannedAt.Value.AddHours(1), CancellationToken.None);
        var moved = (await store.ReadAll(CancellationToken.None)).Single();
        Expect.That(moved.PlannedAt is null && moved.LastProblem is null && moved.NextAt == planned.PlannedAt.Value.AddHours(1) && moved.LastRun == planned.RunName, $"the next time, but it is {moved}");
    }

    private static async Task WrongSchedulesAreRefused()
    {
        foreach (var rhythm in new[] { Every(0), Every(20_000), new Rhythm(null, "25:00", EveryDay, "UTC"), new Rhythm(null, "02:00", [], "UTC"), new Rhythm(null, "02:00", EveryDay, "Moon/Base") })
            await Expect.Throws<UserDecisionNeededException>(() => { rhythm.EnsureRight(); return Task.CompletedTask; });
    }

    private static async Task PagesManageSchedules()
    {
        await using var pages = await TestPages.Open(isDeployed: true, hasTables: true);
        var nightly = new { everyMinutes = 5 };
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/prod/schedules", new { script = "orders-dated", rhythm = nightly, lastHours = 24 })).Contains("Type the name of the place"), "a schedule in production to need a confirmation");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/prod/schedules", new { script = "orders-dated", rhythm = nightly, lastHours = 24, answers = new[] { "prod" } })).Contains("Type YES"), "one answer not to be enough");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/prod/schedules/1/delete", new { answers = new[] { "prod" } })).Contains("Type YES"), "a schedule in production not to be deleted without both answers");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/load/schedules", new { script = "orders-old", rhythm = nightly, lastHours = 24 })).Contains(".DateField("), "dates to need a date field");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/load/schedules", new { script = "orders-dated", rhythm = nightly })).Contains("always needs dates"), "a schedule without dates to be refused");
        Expect.Equal(HttpStatusCode.OK, (await pages.Send(HttpMethod.Post, "api/places/load/schedules", new { script = "orders-dated", rhythm = nightly, lastHours = 24 })).Status, "adding");
        async Task<JsonNode> Read() => (await pages.Send(HttpMethod.Get, "api/places/load/schedules")).Body!.AsArray().Single()!;
        var added = await Read();
        Expect.Equal("Dana, orders-dated, True", $"{added["createdBy"]}, {added["script"]}, {added["isActive"]!.GetValue<bool>()}", "new schedule");
        await pages.Send(HttpMethod.Post, $"api/places/load/schedules/{added["id"]}/pause");
        Expect.Equal(false, (await Read())["isActive"]!.GetValue<bool>(), "after the pause");
        await pages.Send(HttpMethod.Post, $"api/places/load/schedules/{added["id"]}/resume", new { });
        Expect.Equal(true, (await Read())["isActive"]!.GetValue<bool>(), "after going on");
        await pages.Send(HttpMethod.Post, $"api/places/load/schedules/{added["id"]}/delete", new { });
        Expect.Equal(0, (await pages.Send(HttpMethod.Get, "api/places/load/schedules")).Body!.AsArray().Count, "schedules at the end");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/load/schedules", new { script = "orders-check", rhythm = nightly })).Contains("needs one time range"), "a comparison without a time range to be refused");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/places/load/schedules", new { script = "orders-check", rhythm = nightly, lastHours = 24, everything = true })).Contains("needs one time range"), "two answers to be refused");
        foreach (var records in new object[] { new { script = "orders-check", rhythm = nightly, lastHours = 24 }, new { script = "orders-check", rhythm = nightly, everything = true } })
            Expect.Equal(HttpStatusCode.OK, (await pages.Send(HttpMethod.Post, "api/places/load/schedules", records)).Status, "adding a comparison");
        await using var watching = await TestPages.Open(isDeployed: true, mayChangeProduction: false);
        Expect.That((await watching.FindProblem(HttpMethod.Post, "api/places/prod/schedules", new { script = "orders-old", rhythm = nightly, answers = new[] { "prod", "YES" } })).Contains("may only look"), "production to be only for looking");
    }

    private static async Task<Schedule> Add(ScheduleStore store)
    {
        await store.Add("orders-country", null, Every(60), 24, "Dana", CancellationToken.None);
        return (await store.ReadAll(CancellationToken.None)).Single();
    }

    private static Rhythm Every(int minutes) => new(minutes, null, null, null);

    private static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static TimeZoneInfo CreateZoneWithSummerTime()
    {
        var starts = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 29);
        var ends = TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 10, 25);
        return TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(2), "test", "test", "test summer", [TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1), starts, ends)]);
    }
}
