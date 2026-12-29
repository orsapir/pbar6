using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Memory;

public sealed class MemoryShelf(SqlSession session, string kind, string place = MemoryTable.NoPlace, long runId = MemoryTable.NoRun)
{
    private const string ThisShelf = "RUN_ID = :run_id and KIND = :kind and PLACE = :place";
    private const string Select = $"select ITEM, BODY, STATE, REMARK, NUMBER_VALUE from {MemoryTable.Name} where {ThisShelf}";
    private const string Insert = $"insert into {MemoryTable.Name} (RUN_ID, KIND, PLACE, ITEM, BODY, STATE, REMARK, NUMBER_VALUE) values (:run_id, :kind, :place, :item, :body, :state, :remark, :number_value)";

    private readonly SqlArgument[] shelf = [("run_id", runId), ("kind", kind), ("place", place)];

    public async Task<IReadOnlyList<MemoryRow>> ReadAll() => await session.Read(Select, ReadRow, shelf);

    public async Task<IReadOnlyList<MemoryRow>> ReadLast(int count, string? before = null) => await session.Read(
        session.Dialect.LimitRows($"{Select}{(before is null ? "" : " and ITEM < :before")} order by ITEM desc", count), ReadRow, before is null ? shelf : [.. shelf, ("before", before)]);

    public async Task<bool> Lock(string item) => await session.Execute($"update {MemoryTable.Name} set NUMBER_VALUE = NUMBER_VALUE where {ThisShelf} and ITEM = :item", [.. shelf, ("item", item)]) == 1;

    public async Task<MemoryRow?> Find(string item) => (await Find([item])).SingleOrDefault();

    public async Task<IReadOnlyList<MemoryRow>> Find(IEnumerable<string> items)
    {
        var rows = new List<MemoryRow>();
        foreach (var part in SqlIdList.Split(items))
            rows.AddRange(await session.Read($"{Select} and ITEM in ({SqlIdList.Placeholders(part)})", ReadRow, [.. shelf, .. SqlIdList.Arguments(part)]));
        return rows;
    }

    public Task Add(IReadOnlyCollection<MemoryRow> rows) => session.ExecuteForEach(Insert, rows, Describe);

    public async Task AddMissing(IEnumerable<MemoryRow> rows)
    {
        var outcomes = await session.ExecuteRows(Insert, rows.Select(Describe).ToList());
        if (outcomes.FirstOrDefault(outcome => outcome.Problem is not null && !session.Dialect.IsUniqueViolation(outcome.Problem))?.Problem is { } problem) throw problem;
    }

    public async Task Replace(IReadOnlyCollection<MemoryRow> rows)
    {
        await Delete(rows.Select(row => row.Item));
        await Add(rows);
    }

    public async Task Delete(IEnumerable<string> items)
    {
        foreach (var part in SqlIdList.Split(items))
            await session.Execute($"delete from {MemoryTable.Name} where {ThisShelf} and ITEM in ({SqlIdList.Placeholders(part)})", [.. shelf, .. SqlIdList.Arguments(part)]);
    }

    public Task SetState(string item, string state) => session.Execute($"update {MemoryTable.Name} set STATE = :state where {ThisShelf} and ITEM = :item", [("state", state), .. shelf, ("item", item)]);

    public async Task<bool> TryMove(string item, long expectedNumber, long nextNumber, string? body = null) => await session.Execute(
        $"update {MemoryTable.Name} set NUMBER_VALUE = :next_number, BODY = :body where {ThisShelf} and ITEM = :item and NUMBER_VALUE = :expected_number",
        [("next_number", nextNumber), ("body", body), .. shelf, ("item", item), ("expected_number", expectedNumber)]) == 1;

    public async Task<int> DeleteFirst(int count)
    {
        var first = session.Dialect.LimitRows($"select ITEM from {MemoryTable.Name} where {ThisShelf} order by ITEM", count);
        var border = (await session.Read($"select max(ITEM) from ({first}) first_items", row => row.TextOrNull(0), shelf)).Single();
        return border is null ? 0 : await session.Execute($"delete from {MemoryTable.Name} where {ThisShelf} and ITEM <= :border", [.. shelf, ("border", border)]);
    }

    public static async Task<IReadOnlyList<string>> ListPlaces(SqlSession session, string kind, long runId)
    {
        var places = new List<string>();
        while (await FindNextPlace(session, kind, runId, places.LastOrDefault()) is { } next) places.Add(next);
        return places;
    }

    private static async Task<string?> FindNextPlace(SqlSession session, string kind, long runId, string? last)
    {
        var sql = $"select min(PLACE) from {MemoryTable.Name} where RUN_ID = :run_id and KIND = :kind{(last is null ? "" : " and PLACE > :last")}";
        SqlArgument[] arguments = [("run_id", runId), ("kind", kind)];
        return (await session.Read(sql, row => row.TextOrNull(0), last is null ? arguments : [.. arguments, ("last", last)])).Single();
    }

    private SqlArgument[] Describe(MemoryRow row) => [.. shelf, ("item", row.Item), ("body", row.Body), ("state", row.State), ("remark", row.Remark), ("number_value", row.NumberValue)];

    private static MemoryRow ReadRow(SqlRow row) => new(row.Text(0), row.TextOrNull(1), row.TextOrNull(2), row.TextOrNull(3), row.NumberOrNull(4));
}
