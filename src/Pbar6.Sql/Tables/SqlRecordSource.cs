using System.Globalization;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables;

public sealed class SqlRecordSource(SqlDatabase database, TableMapping mapping, ColumnMapping? dateColumn = null, TimeWindow? window = null) : IDatedSource, IInspectableFields
{
    private static readonly Type[] DateTypes = [typeof(DateTime), typeof(long)];

    private readonly TimeWindow dates = window ?? TimeWindow.Everything;

    public IDatedSource UseDateField(string field) => mapping.FindColumn(field) is var column && DateTypes.Contains(column.Type)
        ? new SqlRecordSource(database, mapping, column, dates)
        : throw new UserDecisionNeededException($"{field} of {mapping.Table} can't be used for dates. It must be a DateTime, or a long with milliseconds.");

    public IDatedSource During(TimeWindow wanted) => dateColumn is not null || wanted.IsEverything
        ? new SqlRecordSource(database, mapping, dateColumn, wanted)
        : throw new UserDecisionNeededException($"The script does not say which column of {mapping.Table} holds the date. Add .DateField(row => row.SomeDate) to the script.");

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
        if (dates.From is not null) conditions.Add($"{dateColumn!.Name} >= :from_time");
        if (dates.Until is not null) conditions.Add($"{dateColumn!.Name} < :until_time");
        return conditions.Count == 0 ? "" : " where " + string.Join(" and ", conditions);
    }

    private SqlArgument[] RangeArguments(KeyRange range)
    {
        var arguments = new List<SqlArgument>();
        if (range.AfterId is not null) arguments.Add(("after_id", mapping.ToIdParameter(range.AfterId)));
        if (range.UpToId is not null) arguments.Add(("up_to_id", mapping.ToIdParameter(range.UpToId)));
        if (dates.From is { } from) arguments.Add(("from_time", ToDateParameter(from)));
        if (dates.Until is { } until) arguments.Add(("until_time", ToDateParameter(until)));
        return [.. arguments];
    }

    private object ToDateParameter(DateTimeOffset time) => dateColumn!.Type == typeof(long)
        ? time.ToUnixTimeMilliseconds()
        : database.Dialect.ToParameter(JsonValue.Create(time.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)), typeof(DateTime));
}
