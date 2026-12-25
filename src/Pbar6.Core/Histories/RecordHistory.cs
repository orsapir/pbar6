namespace Pbar6.Core.Histories;

public sealed record RecordHistory(string Target, string Id, bool AddedByRun, Dictionary<string, FieldHistory> Fields)
{
    public HistoryPosition Position => new(Target, Id);

    public bool StillHoldsWhatTheRunAdded(JsonObject fields) => AddedByRun && Fields.All(field => field.Value.WasPlanned(fields[field.Key]));

    public JsonObject ShowBeforeRun(JsonObject fields)
    {
        var before = (JsonObject)fields.DeepClone();
        foreach (var (name, field) in Fields.Where(field => field.Value.WasPlanned(fields[field.Key])))
        {
            if (field.ExistedBeforeRun) before[name] = field.ValueBeforeRun?.DeepClone();
            else before.Remove(name);
        }
        return before;
    }
}
