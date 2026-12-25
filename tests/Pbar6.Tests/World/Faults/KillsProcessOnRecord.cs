using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Tests.World.Disturbances;

namespace Pbar6.Tests.World.Faults;

public sealed class KillsProcessOnRecord(IRecordComputation inner, string dangerousId) : IRecordComputation
{
    public Task<IReadOnlyList<Wish>> Compute(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) =>
        records.Any(record => record.Id == dangerousId) ? throw new ProcessDiedException() : inner.Compute(records, cancellation);

    public int MostSampleRecords => inner.MostSampleRecords;

    public IReadOnlyCollection<string> ListWrittenFields(string target) => inner.ListWrittenFields(target);

    public bool Wants(SourceRecord record) => inner.Wants(record);

    public Task<IReadOnlyList<string>> FindIdsUnsafeToRepeat(IReadOnlyList<SourceRecord> records, CancellationToken cancellation) => inner.FindIdsUnsafeToRepeat(records, cancellation);
}
