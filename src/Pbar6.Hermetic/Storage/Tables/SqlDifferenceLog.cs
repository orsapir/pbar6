using Pbar6.Hermetic.Checking;
using Pbar6.Sql.Access;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlDifferenceLog(SqlDatabase database) : IDifferenceLog
{
    public const string HarmlessVerdict = "harmless";

    public Task Record(string chain, IReadOnlyList<FoundDifference> found, CancellationToken cancellation) => database.Change(async session =>
    {
        var now = await session.ReadNumber($"select {session.Dialect.CurrentTimeInMilliseconds} from {OneRow}", ("chain", chain));
        var known = (await session.Read("select STEP, RECORD_ID, FIELD, PATTERN, FIRST_SEEN from PBAR6_DIFFERENCE where CHAIN = :chain",
            row => (Key: (row.Text(0), row.Text(1), row.Text(2), row.Text(3)), FirstSeen: row.Number(4)), ("chain", chain))).ToDictionary(entry => entry.Key, entry => entry.FirstSeen);
        await session.Execute("delete from PBAR6_DIFFERENCE where CHAIN = :chain", ("chain", chain));
        await session.ExecuteForEach(
            "insert into PBAR6_DIFFERENCE (CHAIN, STEP, RECORD_ID, FIELD, PATTERN, LEFT_VALUE, RIGHT_VALUE, FIRST_SEEN, LAST_SEEN) values (:chain, :step, :record_id, :field, :pattern, :left_value, :right_value, :first_seen, :last_seen)",
            found,
            difference =>
            [
                ("chain", chain), ("step", difference.Step), ("record_id", difference.RecordId), ("field", difference.Field), ("pattern", difference.Pattern), ("left_value", difference.Left), ("right_value", difference.Right),
                ("first_seen", known.GetValueOrDefault((difference.Step, difference.RecordId, difference.Field, difference.Pattern), now)), ("last_seen", now),
            ]);
    }, cancellation);

    public Task<IReadOnlyList<DifferenceGroup>> ReadOpenGroups(string chain, TimeSpan allowedDelay, CancellationToken cancellation) => database.Query<IReadOnlyList<DifferenceGroup>>(async session =>
    {
        var groups = await session.Read($"""
            select d.STEP, d.FIELD, d.PATTERN, count(*), min(d.FIRST_SEEN), min(d.RECORD_ID)
            from PBAR6_DIFFERENCE d
            where d.CHAIN = :chain and d.FIRST_SEEN <= {session.Dialect.CurrentTimeInMilliseconds} - :delay
              and not exists (select 1 from PBAR6_DIFFERENCE_RULE r where r.CHAIN = d.CHAIN and r.STEP = d.STEP and r.FIELD = d.FIELD and r.PATTERN = d.PATTERN and r.APPROVED_BY is not null and r.VERDICT = :harmless)
            group by d.STEP, d.FIELD, d.PATTERN
            order by count(*) desc
            """.ReplaceLineEndings("\n"),
            row => (Step: row.Text(0), Field: row.Text(1), Pattern: row.Text(2), Records: row.Number(3), Since: row.Number(4), ExampleId: row.Text(5)),
            ("chain", chain), ("delay", (long)allowedDelay.TotalMilliseconds), ("harmless", HarmlessVerdict));
        var described = new List<DifferenceGroup>();
        foreach (var group in groups)
        {
            var example = (await session.Read("select LEFT_VALUE, RIGHT_VALUE from PBAR6_DIFFERENCE where CHAIN = :chain and STEP = :step and FIELD = :field and RECORD_ID = :record_id",
                row => (Left: row.TextOrNull(0), Right: row.TextOrNull(1)), ("chain", chain), ("step", group.Step), ("field", group.Field), ("record_id", group.ExampleId))).First();
            var proposal = (await session.Read("select VERDICT, REASON from PBAR6_DIFFERENCE_RULE where CHAIN = :chain and STEP = :step and FIELD = :field and PATTERN = :pattern",
                row => (Verdict: row.Text(0), Reason: row.Text(1)), ("chain", chain), ("step", group.Step), ("field", group.Field), ("pattern", group.Pattern))).FirstOrDefault();
            described.Add(new DifferenceGroup(GroupId.Create(group.Step, group.Field, group.Pattern), group.Step, group.Field, group.Pattern, group.Records, DateTimeOffset.FromUnixTimeMilliseconds(group.Since), group.ExampleId, example.Left ?? "", example.Right ?? "", proposal.Verdict, proposal.Reason));
        }
        return described;
    }, cancellation);

    private const string OneRow = "(select count(*) as ONE from PBAR6_DIFFERENCE where CHAIN = :chain) one_row";
}
