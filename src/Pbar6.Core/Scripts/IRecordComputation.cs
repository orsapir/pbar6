using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts.Wishes;

namespace Pbar6.Core.Scripts;

public interface IRecordComputation
{
    int MostSampleRecords { get; }

    IReadOnlyCollection<string> ListWrittenFields(string target);

    Task<IReadOnlyList<Wish>> Compute(IReadOnlyList<SourceRecord> records, CancellationToken cancellation);

    Task<IReadOnlyList<string>> FindIdsUnsafeToRepeat(IReadOnlyList<SourceRecord> records, CancellationToken cancellation);
}
