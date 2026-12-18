using Pbar6.Core.Records.Writing;

namespace Pbar6.Core.Records.Reading;

public sealed record SourceRecord(string Id, JsonObject Fields, object ChangeMarker)
{
    public StoredRecord AsStored() => new(Id, Fields, ChangeMarker);
}
