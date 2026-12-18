using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Databases.Sources;

public interface IRecordSource : IRecordReader
{
    Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation);

    Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation);

    Task<string?> PeekNextId(KeyRange range, CancellationToken cancellation);
}
