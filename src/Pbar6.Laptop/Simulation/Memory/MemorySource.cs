using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Laptop.Simulation.Memory;

public sealed class MemorySource(MemoryRecords records) : IRecordSource
{
    public Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation)
    {
        var ids = FindIds(scope).ToList();
        string?[] edges = [scope.AfterId, .. ids.Chunk(recordsPerRange).SkipLast(1).Select(chunk => chunk[^1]), scope.UpToId];
        return Task.FromResult(new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), ids.Count));
    }

    public Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation) => ReadByIds(FindIds(range).Take(limit.Records).ToList(), cancellation);

    public Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<SourceRecord>>((from id in ids let record = records.Find(id) where record is not null select new SourceRecord(id, record.Value.Fields, record.Value.Version)).ToList());

    public Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) => Task.FromResult(NextRecord.At(FindIds(range).FirstOrDefault()));

    private IEnumerable<string> FindIds(KeyRange range)
    {
        var after = range.AfterId is null ? -1 : records.FindPosition(range.AfterId);
        var upTo = range.UpToId is null ? int.MaxValue : records.FindPosition(range.UpToId);
        return records.Ids.Where(id => records.FindPosition(id) is var position && position > after && position <= upTo);
    }
}
