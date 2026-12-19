using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Records.Reading;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables;

public sealed class SqlRecordSource(SqlDatabase database, TableMapping mapping) : IRecordSource, IInspectableFields
{
    public Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation) => database.QuerySnapshot(async session =>
    {
        var recordCount = await session.ReadNumber($"select count(*) from {mapping.Table}{WhereInRange(scope)}", RangeArguments(scope));
        var numbered = $"select {mapping.IdColumn.Name} as record_id, row_number() over (order by {mapping.IdColumn.Name}) as record_number from {mapping.Table}{WhereInRange(scope)}";
        var borders = await session.Read($"select record_id from ({numbered}) numbered where {session.Dialect.Remainder("record_number", recordsPerRange)} = 0 and record_number < {recordCount} order by record_number", row => row.Text(0), RangeArguments(scope));
        string?[] edges = [scope.AfterId, .. borders, scope.UpToId];
        return new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), recordCount);
    }, cancellation);

    public Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation) => database.Query<IReadOnlyList<SourceRecord>>(async session =>
    {
        var records = new List<SourceRecord>();
        var bytes = 0L;
        await session.ReadWhile(
            session.Dialect.LimitRows($"select {mapping.ColumnList} from {mapping.Table}{WhereInRange(range)} order by {mapping.IdColumn.Name}", limit.Records),
            row =>
            {
                records.Add(ReadRecord(row));
                bytes += mapping.EstimateBytes(row);
                return bytes < limit.Bytes;
            },
            RangeArguments(range));
        return records;
    }, cancellation);

    public Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<SourceRecord>>(async session =>
    {
        var records = new List<SourceRecord>();
        foreach (var part in SqlIdList.Split(ids.Select(mapping.ToIdParameter)))
            records.AddRange(await session.Read($"select {mapping.ColumnList} from {mapping.Table} where {mapping.IdColumn.Name} in ({SqlIdList.Placeholders(part)})", ReadRecord, [.. SqlIdList.Arguments(part)]));
        return records;
    }, cancellation);

    public Task<string?> PeekNextId(KeyRange range, CancellationToken cancellation) => database.Query(async session =>
        (await session.Read(
            session.Dialect.LimitRows($"select {mapping.IdColumn.Name} from {mapping.Table}{WhereInRange(range)} order by {mapping.IdColumn.Name}", 1),
            row => row.Text(0),
            RangeArguments(range))).FirstOrDefault(), cancellation);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) =>
        new TableFieldInspector(database, mapping.Table).InspectFields(usage, fields, cancellation);

    private SourceRecord ReadRecord(SqlRow row)
    {
        var fields = mapping.ReadFields(row, database.Dialect);
        return new SourceRecord(mapping.ReadId(row), fields, fields);
    }

    private string WhereInRange(KeyRange range)
    {
        var conditions = new List<string>();
        if (range.AfterId is not null) conditions.Add($"{mapping.IdColumn.Name} > :after_id");
        if (range.UpToId is not null) conditions.Add($"{mapping.IdColumn.Name} <= :up_to_id");
        return conditions.Count == 0 ? "" : " where " + string.Join(" and ", conditions);
    }

    private SqlArgument[] RangeArguments(KeyRange range)
    {
        var arguments = new List<SqlArgument>();
        if (range.AfterId is not null) arguments.Add(("after_id", mapping.ToIdParameter(range.AfterId)));
        if (range.UpToId is not null) arguments.Add(("up_to_id", mapping.ToIdParameter(range.UpToId)));
        return [.. arguments];
    }
}
