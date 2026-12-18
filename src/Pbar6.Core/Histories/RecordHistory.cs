namespace Pbar6.Core.Histories;

public sealed record RecordHistory(string Target, string Id, bool AddedByRun, Dictionary<string, FieldHistory> Fields)
{
    public HistoryPosition Position => new(Target, Id);

    public bool StillHoldsWhatTheRunAdded(JsonObject fields) => AddedByRun && Fields.All(field => field.Value.WasPlanned(fields[field.Key]));
}
