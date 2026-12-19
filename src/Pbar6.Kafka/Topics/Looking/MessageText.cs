using System.Text;

namespace Pbar6.Kafka.Topics.Looking;

public static class MessageText
{
    private static readonly UTF8Encoding Strict = new(false, true);

    public static string? TryRead(byte[]? bytes)
    {
        try { return bytes is null ? null : Strict.GetString(bytes); }
        catch (DecoderFallbackException) { return null; }
    }

    public static JsonObject? TryParse(byte[]? bytes)
    {
        try { return bytes is null ? null : JsonNode.Parse(bytes) as JsonObject; }
        catch (JsonException) { return null; }
    }
}
