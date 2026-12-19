using System.Text.Json.Serialization;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Web.Schedules.Storage;

public sealed class ScheduleStore(SqlDatabase database)
{
    private const string Kind = "schedule";
    private const long FirstVersion = 1;

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }, IgnoreReadOnlyProperties = true };

    public Task<IReadOnlyList<Schedule>> ReadAll(CancellationToken cancellation) => database.Query<IReadOnlyList<Schedule>>(async session =>
        await MemoryTable.Exists(session) ? (await OpenShelf(session).ReadAll()).Select(Read).OrderBy(schedule => schedule.Id).ToList() : [], cancellation);

    public Task<DateTimeOffset> ReadTime(CancellationToken cancellation) => database.Query(ReadTime, cancellation);

    public async Task<long> Add(string script, string? variant, Rhythm rhythm, int? lastHours, string person, CancellationToken cancellation)
    {
        await TaskTables.ForMemory(database).EnsureReady(cancellation);
        return await database.Change(async session =>
        {
            var shelf = OpenShelf(session);
            var id = (await shelf.ReadAll()).Select(row => Read(row).Id).DefaultIfEmpty().Max() + 1;
            var next = rhythm.FindNext(await ReadTime(session));
            var schedule = new Schedule(id, script, variant, rhythm, lastHours, true, person, next, next, null, null, null, null, null, null);
            await shelf.Add([new MemoryRow(id.ToString(), Write(schedule), NumberValue: FirstVersion)]);
            return id;
        }, cancellation);
    }

    public Task Delete(long id, CancellationToken cancellation) => database.Change(session => OpenShelf(session).Delete([id.ToString()]), cancellation);

    public Task Pause(long id, CancellationToken cancellation) => Change(id, (schedule, _) => schedule with { IsActive = false }, cancellation);

    public Task Resume(Schedule schedule, DateTimeOffset next, CancellationToken cancellation) => Change(schedule.Id, (current, _) => current with { IsActive = true, NextAt = next, TryAt = next }, cancellation);

    public Task<bool> TryClaim(Schedule schedule, DateTimeOffset plannedAt, TimeSpan lease, CancellationToken cancellation) => Change(
        schedule.Id,
        (current, now) => current.IsActive && current.NextAt == schedule.NextAt && current.IsFreeAt(now) ? current with { BusyUntil = now + lease, PlannedAt = current.PlannedAt ?? plannedAt } : null,
        cancellation);

    public Task Renew(long id, TimeSpan lease, CancellationToken cancellation) => Change(id, (schedule, now) => schedule with { BusyUntil = now + lease }, cancellation);

    public Task Release(long id, CancellationToken cancellation) => Change(id, (schedule, _) => schedule with { BusyUntil = null }, cancellation);

    public Task End(Schedule schedule, ScheduleState state, string? problem, DateTimeOffset next, DateTimeOffset tryAt, CancellationToken cancellation) => Change(
        schedule.Id,
        (current, now) => current with { BusyUntil = null, PlannedAt = current.NextAt == next ? current.PlannedAt : null, NextAt = next, TryAt = tryAt, LastRun = schedule.RunName, LastEndedAt = now, LastState = state, LastProblem = problem },
        cancellation);

    private async Task<bool> Change(long id, Func<Schedule, DateTimeOffset, Schedule?> change, CancellationToken cancellation)
    {
        while (true)
            if (await database.Change(session => TryChange(session, id.ToString(), change), cancellation) is { } hasChanged) return hasChanged;
    }

    private static async Task<bool?> TryChange(SqlSession session, string id, Func<Schedule, DateTimeOffset, Schedule?> change)
    {
        var shelf = OpenShelf(session);
        if (await shelf.Find(id) is not { } row || change(Read(row), await ReadTime(session)) is not { } changed) return false;
        var version = row.NumberValue!.Value;
        return await shelf.TryMove(id, version, version + 1, Write(changed)) ? true : null;
    }

    private static MemoryShelf OpenShelf(SqlSession session) => new(session, Kind);

    private static string Write(Schedule schedule) => JsonSerializer.Serialize(schedule, Format);

    private static Schedule Read(MemoryRow row) => JsonSerializer.Deserialize<Schedule>(row.Body!, Format)!;

    private static async Task<DateTimeOffset> ReadTime(SqlSession session) => DateTimeOffset.FromUnixTimeMilliseconds(await session.ReadNumber($"select {session.Dialect.CurrentTimeInMilliseconds} {session.Dialect.FromNothing}"));
}
