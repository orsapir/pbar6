using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Schema;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Configuration.Explaining;

public static class SettingsSchema
{
    private const string Required = "required";

    public static JsonObject Create()
    {
        var exporter = new JsonSchemaExporterOptions { TransformSchemaNode = AddDescription, TreatNullObliviousAsNonNullable = true };
        var schema = (JsonObject)SettingsFiles.Format.GetJsonSchemaAsNode(typeof(PlatformSettings), exporter);
        schema.Remove(Required);
        ((JsonObject)schema["properties"]!)["$schema"] = new JsonObject { ["type"] = "string" };
        return schema;
    }

    private static JsonNode AddDescription(JsonSchemaExporterContext context, JsonNode schema)
    {
        if (schema is JsonObject details && context.PropertyInfo?.AttributeProvider is PropertyInfo property && property.GetCustomAttribute<DescriptionAttribute>() is { } attribute)
            details.Insert(0, "description", attribute.Description);
        return schema;
    }
}
