using Pbar6.Hermetic.Checking;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlDifferenceLog(SqlDatabase database) : IDifferenceLog
{
    private const string Kind = "difference";
    private const char EndOfChain = '|';
    private const char AfterEndOfChain = '}';
    private const string OfChain = "RUN_ID = :run_id and KIND = :kind and PLACE > :first_place and PLACE < :last_place";

    public Task Record(string chain, IReadOnlyList<FoundDifference> found, CancellationToken cancellation) => database.Change(async session =>
    {
        var now = await session.ReadNumber($"select {session.Dialect.CurrentTimeInMilliseconds} {session.Dialect.FromNothing}");
        var firstSeen = (await session.Read($"select PLACE, ITEM, NUMBER_VALUE from {MemoryTable.Name} where {OfChain}", row => (Key: (row.Text(0), row.Text(1)), FirstSeen: row.Number(2)), Arguments(chain))).ToDictionary(entry => entry.Key, entry => entry.FirstSeen);
        await session.Execute($"delete from {MemoryTable.Name} where {OfChain}", Arguments(chain));
        foreach (var group in found.GroupBy(difference => DescribePlace(chain, GroupId.Create(difference.Step, difference.Field, difference.Pattern))))
            await new MemoryShelf(session, Kind, group.Key).Add(group.Select(difference => new MemoryRow(
                difference.RecordId,
                JsonSerializer.Serialize(new StoredDifference(difference.Step, difference.Field, difference.Pattern, difference.Left, difference.Right)),
                NumberValue: firstSeen.GetValueOrDefault((group.Key, difference.RecordId), now))).ToList());
    }, cancellation);

    public Task<IReadOnlyList<DifferenceGroup>> ReadOpenGroups(string chain, TimeSpan allowedDelay, CancellationToken cancellation) => database.Query<IReadOnlyList<DifferenceGroup>>(async session =>
    {
        var rules = await SqlDifferenceRules.Read(session, chain);
        var groups = await session.Read(
            $"select PLACE, count(*), min(NUMBER_VALUE), min(ITEM) from {MemoryTable.Name} where {OfChain} and NUMBER_VALUE <= {session.Dialect.CurrentTimeInMilliseconds} - :delay group by PLACE order by count(*) desc",
            row => (Place: row.Text(0), Records: row.Number(1), Since: row.Number(2), ExampleId: row.Text(3)),
            [.. Arguments(chain), ("delay", (long)allowedDelay.TotalMilliseconds)]);
        var described = new List<DifferenceGroup>();
        foreach (var group in groups)
        {
            var id = group.Place[(chain.Length + 1)..];
            var rule = rules.GetValueOrDefault(id);
            if (rule is { HidesDifferences: true }) continue;
            var example = JsonSerializer.Deserialize<StoredDifference>((await new MemoryShelf(session, Kind, group.Place).Find(group.ExampleId))!.Body!)!;
            described.Add(new DifferenceGroup(id, example.Step, example.Field, example.Pattern, group.Records, DateTimeOffset.FromUnixTimeMilliseconds(group.Since), group.ExampleId, example.Left ?? "", example.Right ?? "", rule?.Verdict, rule?.Reason));
        }
        return described;
    }, cancellation);

    private static string DescribePlace(string chain, string groupId) => $"{chain}{EndOfChain}{groupId}";

    private static SqlArgument[] Arguments(string chain) => [("run_id", MemoryTable.NoRun), ("kind", Kind), ("first_place", $"{chain}{EndOfChain}"), ("last_place", $"{chain}{AfterEndOfChain}")];
}
