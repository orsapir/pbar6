namespace Pbar6.Core.Records.Writing;

public sealed record RecordChange(string Id, ChangeKind Kind, JsonObject NewValues, StoredRecord? Seen, IReadOnlyList<string> FieldsToDrop)
{
    public static RecordChange Add(string id, JsonObject wholeRecord) => new(id, ChangeKind.Add, wholeRecord, null, []);

    public static RecordChange Remove(StoredRecord seen) => new(seen.Id, ChangeKind.Remove, [], seen, []);

    public static RecordChange Update(StoredRecord seen, JsonObject newValues, IReadOnlyList<string> fieldsToDrop) => new(seen.Id, ChangeKind.Update, newValues, seen, fieldsToDrop);

    public bool ChangesNothing => Kind == ChangeKind.Update && NewValues.Count == 0 && FieldsToDrop.Count == 0;
}
