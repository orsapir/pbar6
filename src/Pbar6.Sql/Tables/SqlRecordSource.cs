using System.Globalization;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;
using Pbar6.Sql.Tables.Partitions;
using Pbar6.Sql.Tables.Slices;

namespace Pbar6.Sql.Tables;

public sealed class SqlRecordSource(SqlDatabase database, TableMapping mapping, PartitionGuide? guide = null, ColumnMapping? dateColumn = null, TimeWindow? window = null) : IDatedSource, IInspectableFields
{
    private static readonly Type[] DateTypes = [typeof(DateTime), typeof(long)];

    private readonly TimeWindow dates = window ?? TimeWindow.Everything;
    private SliceReader? slices;

    public PartitionGuide Partitions { get; } = guide ?? new PartitionGuide(database, mapping);

    public IDatedSource UseDateField(string field)
    {
        var column = mapping.FindColumn(field);
        if (!DateTypes.Contains(column.Type)) throw new UserDecisionNeededException($"{field} of {mapping.Table} can't be used for dates. It must be a DateTime, or a long with milliseconds.");
        Partitions.UseDateField(column);
        return new SqlRecordSource(database, mapping, Partitions, column, dates);
    }

    public IDatedSource During(TimeWindow wanted) => dateColumn is not null || wanted.IsEverything
        ? new SqlRecordSource(database, mapping, Partitions, dateColumn, wanted)
        : throw new UserDecisionNeededException($"The script does not say which column of {mapping.Table} holds the date. Add .DateField(row => row.SomeDate) to the script, or date: row => row.SomeDate to this table in a check.");

    public async Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation) =>
        await FindSlices(scope, cancellation) is { } found ? await found.Plan(scope, recordsPerRange, cancellation) : await PlanById(scope, recordsPerRange, cancellation);

    public Task<long> CountAll(CancellationToken cancellation) => database.Query(session => session.ReadNumber($"select count(*) from {mapping.Table}{WhereInRange(KeyRange.Everything)}", RangeArguments(KeyRange.Everything)), cancellation);

    public async Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation) =>
        await FindSlices(range, cancellation) is { } found ? await found.ReadNext(range, limit, cancellation) : await ReadNextById(range, limit, cancellation);

    public async Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) =>
        await FindSlices(range, cancellation) is { } found ? await found.PeekNext(range, cancellation) : NextRecord.At(await PeekNextById(range, cancellation));

    public async Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation)
    {
        await Partitions.Find(cancellation);
        return (await ReadSizedByIds(ids, cancellation)).Select(entry => entry.Record).ToList();
    }

    public async Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation)
    {
        var concerns = await new TableFieldInspector(database, mapping.Table).InspectFields(usage, fields, cancellation);
        return await Partitions.FindUnreadColumn(cancellation) is { } column
            ? [.. concerns, new FieldConcern(column, Concern.WorthALook, $"{mapping.Table} is partitioned by it, but the script does not read it. With a property for it, pbar6 reads partition by partition, which is much faster")]
            : concerns;
    }

    private Task<SourcePlan> PlanById(KeyRange scope, int recordsPerRange, CancellationToken cancellation) => database.QuerySnapshot(async session =>
    {
        var recordCount = await session.ReadNumber($"select count(*) from {mapping.Table}{WhereInRange(scope)}", RangeArguments(scope));
        var numbered = $"select {mapping.IdColumn.Name} as record_id, row_number() over (order by {mapping.IdColumn.Name}) as record_number from {mapping.Table}{WhereInRange(scope)}";
        var borders = await session.Read($"select record_id from ({numbered}) numbered where {session.Dialect.Remainder("record_number", recordsPerRange)} = 0 and record_number < {recordCount} order by record_number", row => row.Text(0), RangeArguments(scope));
        string?[] edges = [scope.AfterId, .. borders, scope.UpToId];
        return new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), recordCount);
    }, cancellation);

    private Task<IReadOnlyList<SourceRecord>> ReadNextById(KeyRange range, BatchLimit limit, CancellationToken cancellation) => database.Query<IReadOnlyList<SourceRecord>>(async session =>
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

    private Task<string?> PeekNextById(KeyRange range, CancellationToken cancellation) => database.Query(async session =>
        (await session.Read(
            session.Dialect.LimitRows($"select {mapping.IdColumn.Name} from {mapping.Table}{WhereInRange(range)} order by {mapping.IdColumn.Name}", 1),
            row => row.Text(0),
            RangeArguments(range))).FirstOrDefault(), cancellation);

    private async Task<SliceReader?> FindSlices(KeyRange range, CancellationToken cancellation)
    {
        var usesTime = TimePosition.IsUsedBy(range);
        if (!usesTime && range != KeyRange.Everything) return null;
        if (await Partitions.Find(cancellation) is { } time) return slices ??= new SliceReader(database, mapping, Partitions, time, (DateConditions(), DateArguments()), ReadSizedByIds);
        return usesTime ? throw new UserDecisionNeededException($"This run was cut by the date of {mapping.Table}, but the table is not partitioned by it any more. Start over with 'run --new'.") : null;
    }

    private Task<IReadOnlyList<(SourceRecord Record, long Bytes)>> ReadSizedByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation) => database.Query<IReadOnlyList<(SourceRecord, long)>>(async session =>
    {
        var records = new List<(SourceRecord Record, long Bytes)>();
        var time = Partitions.Known;
        if (time is not null)
            foreach (var part in ids.Select(id => (Id: id, Minute: Partitions.Times.Find(id))).Where(entry => entry.Minute is not null).OrderBy(entry => entry.Minute).Chunk(SqlIdList.MostIdsPerStatement))
                records.AddRange(await ReadPart(session, part.Select(entry => entry.Id), $" and {time.Column} >= :part_from and {time.Column} < :part_until", ("part_from", time.StartOf(part[0].Minute!.Value)), ("part_until", time.StartOf(part[^1].Minute!.Value + 1))));
        var found = records.Select(entry => entry.Record.Id).ToHashSet();
        foreach (var part in ids.Where(id => !found.Contains(id)).Chunk(SqlIdList.MostIdsPerStatement)) records.AddRange(await ReadPart(session, part, ""));
        return records;
    }, cancellation);

    private Task<List<(SourceRecord Record, long Bytes)>> ReadPart(SqlSession session, IEnumerable<string> ids, string condition, params SqlArgument[] arguments)
    {
        var parameters = ids.Select(mapping.ToIdParameter).ToArray();
        return session.Read($"select {mapping.ColumnList} from {mapping.Table} where {mapping.IdColumn.Name} in ({SqlIdList.Placeholders(parameters)}){condition}", row => (ReadRecord(row), mapping.EstimateBytes(row)), [.. SqlIdList.Arguments(parameters), .. arguments]);
    }

    private SourceRecord ReadRecord(SqlRow row)
    {
        var fields = mapping.ReadFields(row, database.Dialect);
        var id = mapping.ReadId(row);
        if (Partitions.Known?.FindMinute(fields) is { } minute) Partitions.Times.Remember(id, minute);
        return new SourceRecord(id, fields, fields);
    }

    private string WhereInRange(KeyRange range)
    {
        var conditions = new List<string>();
        if (range.AfterId is not null) conditions.Add($"{mapping.IdColumn.Name} > :after_id");
        if (range.UpToId is not null) conditions.Add($"{mapping.IdColumn.Name} <= :up_to_id");
        conditions.AddRange(DateConditions());
        return conditions.Count == 0 ? "" : " where " + string.Join(" and ", conditions);
    }

    private SqlArgument[] RangeArguments(KeyRange range)
    {
        var arguments = new List<SqlArgument>();
        if (range.AfterId is not null) arguments.Add(("after_id", mapping.ToIdParameter(range.AfterId)));
        if (range.UpToId is not null) arguments.Add(("up_to_id", mapping.ToIdParameter(range.UpToId)));
        arguments.AddRange(DateArguments());
        return [.. arguments];
    }

    private IEnumerable<string> DateConditions()
    {
        if (dates.From is not null) yield return $"{dateColumn!.Name} >= :from_time";
        if (dates.Until is not null) yield return $"{dateColumn!.Name} < :until_time";
    }

    private IEnumerable<SqlArgument> DateArguments()
    {
        if (dates.From is { } from) yield return new SqlArgument("from_time", ToDateParameter(from));
        if (dates.Until is { } until) yield return new SqlArgument("until_time", ToDateParameter(until));
    }

    private object ToDateParameter(DateTimeOffset time) => dateColumn!.Type == typeof(long)
        ? time.ToUnixTimeMilliseconds()
        : database.Dialect.ToParameter(JsonValue.Create(time.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)), typeof(DateTime));
}
