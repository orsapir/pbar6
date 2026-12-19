using Pbar6.Sql.Access;
using Pbar6.Sql.Tables.Mapping;
using Pbar6.Sql.Tables.Partitions;

namespace Pbar6.Sql.Tables.Slices;

public sealed class TimeSlicePlanner(SqlDatabase database, TableMapping mapping, PartitionTime time, Func<TimePosition?, TimePosition?, SliceCondition> limit, TimePositionOrder order)
{
    private const int CrowdedFactor = 2;

    public async Task<(IReadOnlyList<TimePosition> Borders, long Records)> Plan(TimePosition? after, TimePosition? upTo, int recordsPerSlice, CancellationToken cancellation)
    {
        var minutes = await CountMinutes(limit(after, upTo), cancellation);
        var borders = new List<TimePosition>();
        var collected = 0L;
        foreach (var (minute, records) in minutes)
        {
            var isCrowded = records > (long)recordsPerSlice * CrowdedFactor;
            if (collected > 0 && (isCrowded || collected >= recordsPerSlice || minute == TimePosition.WithoutTime))
            {
                borders.Add(TimePosition.Before(minute));
                collected = 0;
            }
            if (isCrowded) borders.AddRange(await SplitMinute(minute, recordsPerSlice, cancellation));
            collected += records;
        }
        return (borders.Where(border => order.IsInside(border, after, upTo) && border != upTo).ToList(), minutes.Sum(minute => minute.Records));
    }

    private async Task<List<(long Minute, long Records)>> CountMinutes(SliceCondition condition, CancellationToken cancellation) =>
        (await database.Query(session => session.Read($"select {time.MinuteOfColumn}, count(*) from {mapping.Table}{condition.Where} group by {time.MinuteOfColumn}", row => (Minute: time.ReadMinute(row.Value(0)) ?? TimePosition.WithoutTime, Records: row.Number(1)), condition.Arguments), cancellation)).OrderBy(minute => minute.Minute).ToList();

    private async Task<IEnumerable<TimePosition>> SplitMinute(long minute, int recordsPerSlice, CancellationToken cancellation)
    {
        var condition = limit(TimePosition.Before(minute), minute == TimePosition.WithoutTime ? null : TimePosition.Before(minute + 1));
        var id = mapping.IdColumn.Name;
        var numbered = $"select {id} as record_id, row_number() over (order by {id}) as record_number from {mapping.Table}{condition.Where}";
        return (await database.Query(session => session.Read($"select record_id from ({numbered}) numbered where {session.Dialect.Remainder("record_number", recordsPerSlice)} = 0 order by record_number", row => row.Text(0), condition.Arguments), cancellation)).Select(border => new TimePosition(minute, border));
    }
}
