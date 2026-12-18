using Pbar6.Core.Values;

namespace Pbar6.Core.Histories;

public sealed class FieldHistory
{
    public bool ExistedBeforeRun { get; set; }
    public JsonNode? ValueBeforeRun { get; set; }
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
