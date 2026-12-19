using System.Text.Json.Serialization;
using Pbar6.Core.Values;

namespace Pbar6.Core.Histories;

public sealed class FieldHistory
{
    [JsonPropertyName("e"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ExistedBeforeRun { get; set; }

    [JsonPropertyName("b"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonNode? ValueBeforeRun { get; set; }

    [JsonPropertyName("p")]
    public List<JsonNode?> PlannedValues { get; set; } = [];

    public bool WasPlanned(JsonNode? value) => PlannedValues.Any(planned => JsonValues.AreSame(planned, value));

    public bool IsBackToBefore(JsonObject fields, string name) =>
        fields.ContainsKey(name) == ExistedBeforeRun && JsonValues.AreSame(fields[name], ValueBeforeRun);

    public void RememberBefore(JsonObject fields, string name)
    {
        ExistedBeforeRun = fields.ContainsKey(name);
        ValueBeforeRun = fields[name]?.DeepClone();
    }

    public void AddPlannedValue(JsonNode? value)
    {
        if (!WasPlanned(value)) PlannedValues.Add(value?.DeepClone());
    }
}
