using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Databases.Sources;

public interface IRecordSource : IRecordReader
{
    Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation);

    async Task<long> CountAll(CancellationToken cancellation) => (await PlanRanges(KeyRange.Everything, int.MaxValue, cancellation)).RecordCount;

    Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation);

    Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation);

    Task ShowNewestRecords(CancellationToken cancellation) => Task.CompletedTask;
}
