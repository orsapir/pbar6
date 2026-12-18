using System.Text.Encodings.Web;
using System.Text.Json.Serialization.Metadata;
using Pbar6.Core.Databases.Targets;

namespace Pbar6.Elasticsearch.Documents;

public sealed class ElasticsearchValueFormat(JsonSerializerOptions serializerOptions) : ITargetValueFormat
{
    public static readonly ElasticsearchValueFormat Default = new(new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new UtcMillisecondsConverter() },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    });

    public JsonSerializerOptions SerializerOptions => serializerOptions;

    public JsonNode? AsStored(JsonNode? value) => value;
}
