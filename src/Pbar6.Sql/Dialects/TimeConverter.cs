using System.Globalization;
using System.Text.Json.Serialization;

namespace Pbar6.Sql.Dialects;

public sealed class TimeConverter(string format) : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.GetDateTime();

    public override void Write(Utf8JsonWriter writer, DateTime time, JsonSerializerOptions options) =>
        writer.WriteStringValue((time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : time).ToString(format, CultureInfo.InvariantCulture));
}
