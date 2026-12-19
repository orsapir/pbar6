using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Execution.Steps.Batches;

public sealed record RecordBatch(IReadOnlyList<string> Ids, IReadOnlyList<SourceRecord> Records, string ReachedPosition)
{
    public bool IsEmpty => Ids.Count == 0;

    public int GoneFromSource => Ids.Count - Records.Count;
}
