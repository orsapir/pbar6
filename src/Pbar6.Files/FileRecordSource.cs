using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Files;

public sealed class FileRecordSource(FileFolder folder, string file, string idField) : IRecordSource
{
    private readonly Lazy<IReadOnlyList<SourceRecord>> records = new(() => folder.ReadLines(file).Select(fields => ToRecord(fields, idField, file)).Order(RecordIdOrder.Instance).ToList());

    public Task<SourcePlan> PlanRanges(KeyRange scope, int recordsPerRange, CancellationToken cancellation)
    {
        var inScope = FindInRange(scope).ToList();
        var borders = inScope.Chunk(recordsPerRange).SkipLast(1).Select(chunk => chunk[^1].Id);
        string?[] edges = [scope.AfterId, .. borders, scope.UpToId];
        return Task.FromResult(new SourcePlan(edges.Zip(edges.Skip(1), (after, upTo) => new KeyRange(after, upTo)).ToList(), inScope.Count));
    }

    public Task<IReadOnlyList<SourceRecord>> ReadNext(KeyRange range, BatchLimit limit, CancellationToken cancellation) =>
        Task.FromResult<IReadOnlyList<SourceRecord>>(FindInRange(range).Take(limit.Records).ToList());

    public Task<IReadOnlyList<SourceRecord>> ReadByIds(IReadOnlyCollection<string> ids, CancellationToken cancellation)
    {
        var wanted = ids.ToHashSet();
        return Task.FromResult<IReadOnlyList<SourceRecord>>(records.Value.Where(record => wanted.Contains(record.Id)).ToList());
    }

    public Task<NextRecord?> PeekNext(KeyRange range, CancellationToken cancellation) => Task.FromResult(NextRecord.At(FindInRange(range).FirstOrDefault()?.Id));

    private IEnumerable<SourceRecord> FindInRange(KeyRange range) => records.Value
        .SkipWhile(record => range.AfterId is not null && RecordIdOrder.CompareIds(record.Id, range.AfterId) <= 0)
        .TakeWhile(record => range.UpToId is null || RecordIdOrder.CompareIds(record.Id, range.UpToId) <= 0);

    private static SourceRecord ToRecord(JsonObject fields, string idField, string file) =>
        new(fields[idField]?.ToString() ?? throw new UserDecisionNeededException($"A line in {file} has no {idField}."), fields, fields);
}
