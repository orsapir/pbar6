using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Records.Reading;

public sealed record SourceRecord(string Id, JsonObject Fields, object ChangeMarker)
{
    private readonly string? position;

    public string Position { get => position ?? Id; init => position = value; }

    public string? Problem { get; init; }

    public StoredRecord AsStored() => new(Id, Fields, ChangeMarker, Problem);
}
