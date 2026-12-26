using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Records.Reading;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.World.Contracts;

public static class SourceContract
{
    private const int RecordsPerRange = 7;
    private const int RecordsPerPage = 3;

    public static async Task Check(IRecordSource source, IReadOnlyList<string> expectedIds, string unknownId)
    {
        Expect.That(expectedIds.Count > RecordsPerRange * 2, $"more than {RecordsPerRange * 2} records to check with");
        await ReaderContract.Check(source, expectedIds, unknownId);
        var records = await ReadInPages(source, KeyRange.Everything);
        var everything = records.Select(record => record.Id).ToList();
        Expect.Equal(everything.Count, everything.Distinct().Count(), "different records when everything is read");
        Expect.That(everything.ToHashSet().SetEquals(expectedIds), $"every record, but {expectedIds.Except(everything).Count()} are missing and {everything.Except(expectedIds).Count()} are strange");
        Expect.Equal((long)everything.Count, await source.CountAll(CancellationToken.None), "counted records without a plan");
        await CheckRanges(source, KeyRange.Everything, everything);
        await CheckRanges(source, new KeyRange(null, records[RecordsPerRange + 1].Position), everything.Take(RecordsPerRange + 2).ToList());
    }

    private static async Task CheckRanges(IRecordSource source, KeyRange scope, IReadOnlyList<string> expectedInOrder)
    {
        var plan = await source.PlanRanges(scope, RecordsPerRange, CancellationToken.None);
        plan.EnsureCovers(scope);
        Expect.Equal((long)expectedInOrder.Count, plan.RecordCount, "counted records");
        Expect.That(plan.Ranges.Count > 1, "more than one range");
        var inRanges = new List<string>();
        foreach (var range in plan.Ranges)
        {
            var records = await ReadInPages(source, range);
            Expect.Equal(records.Select(record => new NextRecord(record.Id, record.Position)).FirstOrDefault(), await source.PeekNext(range, CancellationToken.None), "next record of a range");
            inRanges.AddRange(records.Select(record => record.Id));
        }
        Expect.That(inRanges.SequenceEqual(expectedInOrder), "the ranges to give every record once and in the same order");
    }

    private static async Task<IReadOnlyList<SourceRecord>> ReadInPages(IRecordSource source, KeyRange range)
    {
        var records = new List<SourceRecord>();
        while (await source.ReadNext(range, new BatchLimit(RecordsPerPage, long.MaxValue), CancellationToken.None) is { Count: > 0 } page)
        {
            Expect.That(page.Count <= RecordsPerPage, $"at most {RecordsPerPage} records in a page, but there are {page.Count}");
            Expect.That(records.All(record => record.Id != page[^1].Id), $"every page to go further, but {page[^1].Id} came again");
            records.AddRange(page);
            range = range with { AfterId = page[^1].Position };
        }
        return records;
    }
}
