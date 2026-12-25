#if NET9_0_OR_GREATER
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
#else
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Configuration.Explaining;

public static class SettingsSchema
{
    public static JsonObject Create() => throw new UserDecisionNeededException("This needs .NET 9 or newer. The file config/pbar6.schema.json is already there.");
}
#endif
