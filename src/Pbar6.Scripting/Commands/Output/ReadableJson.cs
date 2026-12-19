using System.Text.Encodings.Web;

namespace Pbar6.Scripting.Commands.Output;

public static class ReadableJson
{
    private static readonly JsonSerializerOptions Format = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string ToReadableText(this JsonNode? value) => value?.ToJsonString(Format) ?? "empty";
}
