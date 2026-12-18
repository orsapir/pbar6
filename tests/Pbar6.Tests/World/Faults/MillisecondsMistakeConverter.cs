using System.Text.Json.Serialization;

namespace Pbar6.Tests.World.Faults;

public sealed class MillisecondsMistakeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64()).UtcDateTime;

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) => writer.WriteNumberValue(new DateTimeOffset(value, TimeSpan.Zero).ToUnixTimeMilliseconds());
}
