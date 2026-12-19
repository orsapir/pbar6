using Pbar6.Sql.Access;

namespace Pbar6.Web.Schedules.Storage;

public sealed class ScheduleStore(SqlDatabase database)
{
    private const string Table = "PBAR6_SCHEDULE";
    private const string Select = $"select ID, SCRIPT_NAME, VARIANT, RHYTHM, LAST_HOURS, IS_ACTIVE, CREATED_BY, NEXT_AT, TRY_AT, PLANNED_AT, BUSY_UNTIL, LAST_RUN, LAST_ENDED_AT, LAST_STATE, LAST_PROBLEM from {Table}";

    private static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyList<Schedule>> ReadAll(CancellationToken cancellation) => database.Query<IReadOnlyList<Schedule>>(async session => await HasTable(session) ? await session.Read($"{Select} order by ID", ReadSchedule) : [], cancellation);

    public Task<DateTimeOffset> ReadTime(CancellationToken cancellation) => database.Query(ReadTime, cancellation);

    public async Task<long> Add(string script, string? variant, Rhythm rhythm, int? lastHours, string person, CancellationToken cancellation)
    {
        await database.Change(async session =>
        {
            var (number, text, longText) = (session.Dialect.NumberType, session.Dialect.ShortTextType, session.Dialect.LongTextType);
            await session.Execute(session.Dialect.CreateTableIfMissing(Table, $"ID {number} not null primary key, SCRIPT_NAME {text} not null, VARIANT {text}, RHYTHM {longText} not null, LAST_HOURS {number}, IS_ACTIVE {number} not null, CREATED_BY {text} not null, NEXT_AT {number} not null, TRY_AT {number} not null, PLANNED_AT {number}, BUSY_UNTIL {number} default 0 not null, LAST_RUN {text}, LAST_ENDED_AT {number}, LAST_STATE {text}, LAST_PROBLEM {longText}"));
        }, cancellation);
        return await database.Change(async session =>
        {
            var id = await session.ReadNumber($"select max(ID) from {Table}") + 1;
            var next = rhythm.FindNext(await ReadTime(session)).ToUnixTimeMilliseconds();
            await session.Execute($"insert into {Table} (ID, SCRIPT_NAME, VARIANT, RHYTHM, LAST_HOURS, IS_ACTIVE, CREATED_BY, NEXT_AT, TRY_AT) values (:id, :script, :variant, :rhythm, :last_hours, 1, :person, :next_at, :try_at)",
                ("id", id), ("script", script), ("variant", variant), ("rhythm", JsonSerializer.Serialize(rhythm, Format)), ("last_hours", (long?)lastHours), ("person", person), ("next_at", next), ("try_at", next));
            return id;
        }, cancellation);
    }

    public Task Delete(long id, CancellationToken cancellation) => database.Change(session => session.Execute($"delete from {Table} where ID = :id", ("id", id)), cancellation);

    public Task Pause(long id, CancellationToken cancellation) => database.Change(session => session.Execute($"update {Table} set IS_ACTIVE = 0 where ID = :id", ("id", id)), cancellation);

    public Task Resume(Schedule schedule, DateTimeOffset next, CancellationToken cancellation) => database.Change(session =>
        session.Execute($"update {Table} set IS_ACTIVE = 1, NEXT_AT = :next_at, TRY_AT = :try_at where ID = :id", ("next_at", next.ToUnixTimeMilliseconds()), ("try_at", next.ToUnixTimeMilliseconds()), ("id", schedule.Id)), cancellation);

    public Task<bool> TryClaim(Schedule schedule, DateTimeOffset plannedAt, TimeSpan lease, CancellationToken cancellation) => database.Change(async session =>
        await session.Execute($"update {Table} set BUSY_UNTIL = {session.Dialect.CurrentTimeInMilliseconds} + :lease, PLANNED_AT = coalesce(PLANNED_AT, :planned_at) where ID = :id and IS_ACTIVE = 1 and NEXT_AT = :next_at and BUSY_UNTIL <= {session.Dialect.CurrentTimeInMilliseconds}",
            ("lease", (long)lease.TotalMilliseconds), ("planned_at", plannedAt.ToUnixTimeMilliseconds()), ("id", schedule.Id), ("next_at", schedule.NextAt.ToUnixTimeMilliseconds())) == 1, cancellation);

    public Task Renew(long id, TimeSpan lease, CancellationToken cancellation) => database.Change(session =>
        session.Execute($"update {Table} set BUSY_UNTIL = {session.Dialect.CurrentTimeInMilliseconds} + :lease where ID = :id", ("lease", (long)lease.TotalMilliseconds), ("id", id)), cancellation);

    public Task Release(long id, CancellationToken cancellation) => database.Change(session => session.Execute($"update {Table} set BUSY_UNTIL = 0 where ID = :id", ("id", id)), cancellation);

    public Task End(Schedule schedule, ScheduleState state, string? problem, DateTimeOffset next, DateTimeOffset tryAt, CancellationToken cancellation) => database.Change(session =>
        session.Execute($"update {Table} set BUSY_UNTIL = 0, PLANNED_AT = case when NEXT_AT = :same_next then PLANNED_AT else null end, NEXT_AT = :next_at, TRY_AT = :try_at, LAST_RUN = :last_run, LAST_ENDED_AT = {session.Dialect.CurrentTimeInMilliseconds}, LAST_STATE = :state, LAST_PROBLEM = :problem where ID = :id",
            ("same_next", next.ToUnixTimeMilliseconds()), ("next_at", next.ToUnixTimeMilliseconds()), ("try_at", tryAt.ToUnixTimeMilliseconds()), ("last_run", schedule.RunName), ("state", state.ToString()), ("problem", problem), ("id", schedule.Id)), cancellation);

    private static async Task<bool> HasTable(SqlSession session) => (await session.Read(session.Dialect.SelectTableNames, row => row.Text(0))).Contains(Table);

    private static async Task<DateTimeOffset> ReadTime(SqlSession session) => DateTimeOffset.FromUnixTimeMilliseconds(await session.ReadNumber($"select {session.Dialect.CurrentTimeInMilliseconds} {session.Dialect.FromNothing}"));

    private static Schedule ReadSchedule(SqlRow row) => new(
        row.Number(0), row.Text(1), row.TextOrNull(2), JsonSerializer.Deserialize<Rhythm>(row.Text(3), Format)!, (int?)row.NumberOrNull(4), row.Number(5) == 1, row.Text(6),
        ToTime(row.Number(7)), ToTime(row.Number(8)), ToTimeOrNull(row.NumberOrNull(9)), ToTimeOrNull(row.NumberOrNull(10)),
        row.TextOrNull(11), ToTimeOrNull(row.NumberOrNull(12)), row.TextOrNull(13) is { } state ? Enum.Parse<ScheduleState>(state) : null, row.TextOrNull(14));

    private static DateTimeOffset ToTime(long milliseconds) => DateTimeOffset.FromUnixTimeMilliseconds(milliseconds);

    private static DateTimeOffset? ToTimeOrNull(long? milliseconds) => milliseconds is { } known ? ToTime(known) : null;
}
