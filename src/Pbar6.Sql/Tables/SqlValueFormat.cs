using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json.Serialization.Metadata;
using Pbar6.Core.Databases.Targets;
using Pbar6.Sql.Dialects;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Sql.Tables;

public sealed class SqlValueFormat(SqlDialect dialect) : ITargetValueFormat
{
    private static readonly ConcurrentDictionary<string, JsonSerializerOptions> OptionsByTimeFormat = [];

    public JsonSerializerOptions SerializerOptions => OptionsByTimeFormat.GetOrAdd(dialect.TimeFormat, CreateOptions);

    public JsonNode? AsStored(JsonNode? value) => dialect.AsStored(value);

    private static JsonSerializerOptions CreateOptions(string timeFormat) => new()
    {
        Converters = { new TimeConverter(timeFormat) },
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseUpper,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { NameFieldsLikeColumns } },
    };

    private static void NameFieldsLikeColumns(JsonTypeInfo type)
    {
        foreach (var field in type.Properties.ToList())
        {
            if (field.AttributeProvider is not PropertyInfo property) continue;
            if (ColumnNaming.IsColumn(property)) field.Name = ColumnNaming.FindName(property);
            else type.Properties.Remove(field);
        }
    }
}
