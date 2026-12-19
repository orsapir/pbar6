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
        var everything = await ReadInPages(source, KeyRange.Everything);
        Expect.Equal(everything.Count, everything.Distinct().Count(), "different records when everything is read");
        Expect.That(everything.ToHashSet().SetEquals(expectedIds), $"every record, but {expectedIds.Except(everything).Count()} are missing and {everything.Except(expectedIds).Count()} are strange");
        await CheckRanges(source, KeyRange.Everything, everything);
        await CheckRanges(source, new KeyRange(null, everything[RecordsPerRange + 1]), everything.Take(RecordsPerRange + 2).ToList());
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
            var ids = await ReadInPages(source, range);
            Expect.Equal(ids.FirstOrDefault(), await source.PeekNextId(range, CancellationToken.None), "next ID of a range");
            inRanges.AddRange(ids);
        }
        Expect.That(inRanges.SequenceEqual(expectedInOrder), "the ranges to give every record once and in the same order");
    }

    private static async Task<IReadOnlyList<string>> ReadInPages(IRecordSource source, KeyRange range)
    {
        var ids = new List<string>();
        while (await source.ReadNext(range, new BatchLimit(RecordsPerPage, long.MaxValue), CancellationToken.None) is { Count: > 0 } page)
        {
            Expect.That(page.Count <= RecordsPerPage, $"at most {RecordsPerPage} records in a page, but there are {page.Count}");
            Expect.That(!ids.Contains(page[^1].Id), $"every page to go further, but {page[^1].Id} came again");
            ids.AddRange(page.Select(record => record.Id));
            range = range with { AfterId = page[^1].Id };
        }
        return ids;
    }
}
