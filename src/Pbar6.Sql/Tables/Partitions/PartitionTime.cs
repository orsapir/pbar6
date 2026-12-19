using System.Globalization;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables.Partitions;

public sealed class PartitionTime(SqlDialect dialect, ColumnMapping column)
{
    private const int MillisecondsPerMinute = 60_000;

    public string Column => column.Name;

    public string MinuteOfColumn => IsNumber ? $"{column.Name} - {dialect.Remainder(column.Name, MillisecondsPerMinute)}" : dialect.TruncateToMinute(column.Name);

    private bool IsNumber => column.Type == typeof(long);

    public long? ReadMinute(object columnValue) => FindMinute(dialect.FromColumn(columnValue, column.Type));

    public long? FindMinute(JsonObject fields) => FindMinute(fields[column.Name]);

    public object StartOf(long minute)
    {
        var time = new DateTime(minute * TimeSpan.TicksPerMinute, DateTimeKind.Utc);
        return IsNumber ? new DateTimeOffset(time).ToUnixTimeMilliseconds() : dialect.ToParameter(JsonValue.Create(time.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture)), typeof(DateTime));
    }

    private long? FindMinute(JsonNode? value) => value is null ? null : ReadTime(value).Ticks / TimeSpan.TicksPerMinute;

    private DateTime ReadTime(JsonNode value) => IsNumber
        ? DateTimeOffset.FromUnixTimeMilliseconds(value.GetValue<long>()).UtcDateTime
        : DateTime.Parse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
}
