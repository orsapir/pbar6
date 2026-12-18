namespace Pbar6.Core.Scripts.Wishes;

public sealed record WantedRecord(string Id, IReadOnlyDictionary<string, JsonObject> FieldsByTarget, IReadOnlyDictionary<string, JsonObject> WholeRecordByTarget) : Wish(Id);
