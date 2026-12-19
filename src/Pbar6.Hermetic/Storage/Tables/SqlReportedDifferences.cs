using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.Memory;

namespace Pbar6.Hermetic.Storage.Tables;

public sealed class SqlReportedDifferences(SqlDatabase database) : IReportedDifferences
{
    private const string Kind = "difference-report";

    public Task<IReadOnlyDictionary<string, long>> Read(string chain, CancellationToken cancellation) => database.Query<IReadOnlyDictionary<string, long>>(async session =>
        (await new MemoryShelf(session, Kind, chain).ReadAll()).ToDictionary(row => row.Item, row => row.NumberValue ?? 0), cancellation);

    public Task Save(string chain, IReadOnlyDictionary<string, long> recordsByGroup, CancellationToken cancellation) => database.Change(async session =>
    {
        var shelf = new MemoryShelf(session, Kind, chain);
        await shelf.Delete((await shelf.ReadAll()).Select(row => row.Item));
        await shelf.Add(recordsByGroup.Select(group => new MemoryRow(group.Key, NumberValue: group.Value)).ToList());
    }, cancellation);
}
