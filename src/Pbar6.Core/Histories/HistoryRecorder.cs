using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Histories;

public static class HistoryRecorder
{
    public static RecordHistory RecordAddition(string target, string id, JsonObject wholeRecord, RecordHistory? earlier)
    {
        var fields = earlier is { AddedByRun: true } ? earlier.Fields : [];
        foreach (var (name, value) in wholeRecord) GetOrCreate(fields, name).AddPlannedValue(value);
        return new RecordHistory(target, id, true, fields);
    }

    public static RecordHistory RecordUpdate(string target, StoredRecord seen, JsonObject newValues, RecordHistory? earlier)
    {
        var fields = earlier?.Fields ?? [];
        foreach (var (name, value) in newValues)
        {
            var isFirstChange = !fields.ContainsKey(name);
            var field = GetOrCreate(fields, name);
            if (isFirstChange || WasChangedByLiveData(field, seen.Fields, name)) field.RememberBefore(seen.Fields, name);
            field.AddPlannedValue(value);
        }
        return new RecordHistory(target, seen.Id, earlier?.AddedByRun ?? false, fields);
    }

    private static bool WasChangedByLiveData(FieldHistory field, JsonObject current, string name) =>
        !field.WasPlanned(current[name]) && !field.IsBackToBefore(current, name);

    private static FieldHistory GetOrCreate(Dictionary<string, FieldHistory> fields, string name)
    {
        if (!fields.TryGetValue(name, out var field)) fields[name] = field = new FieldHistory();
        return field;
    }
}
