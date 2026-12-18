namespace Pbar6.Core.Records.Writing;

public sealed record StoredRecord(string Id, JsonObject Fields, object ChangeMarker, string? Problem = null);
