using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Execution;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Core.Rehearsing;

public sealed class SourceSampler(IRecordSource source, ExecutionSettings settings)
{
    private const int MostPlaces = 50;
    private const int RecordsPerPage = 200;
    private const int MostSkippedRecords = 500;

    public async IAsyncEnumerable<IReadOnlyList<SourceRecord>> ReadFromEverywhere(SourcePlan plan, int records, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellation)
    {
        var places = records >= plan.RecordCount ? 1 : Math.Clamp(records, 1, Math.Min(plan.Ranges.Count, MostPlaces));
        var starts = Enumerable.Range(0, places).Select(place => ChooseStart(plan, place, places)).ToList();
        for (var place = 0; place < places; place++)
        {
            var missing = records / places + (place < records % places ? 1 : 0);
            var slot = new KeyRange(starts[place], starts.ElementAtOrDefault(place + 1));
            var range = places == 1 ? slot : await SkipSomeRecords(slot, plan.RecordCount / plan.Ranges.Count - missing, cancellation);
            while (missing > 0 && await source.ReadNext(range, settings.LimitFor(Math.Min(missing, RecordsPerPage)), cancellation) is { Count: > 0 } page)
            {
                yield return page;
                missing -= page.Count;
                range = range with { AfterId = page[^1].Position };
            }
        }
    }

    private static string? ChooseStart(SourcePlan plan, int place, int places)
    {
        if (place == 0) return plan.Ranges[0].AfterId;
        var (first, end) = ((long)place * plan.Ranges.Count / places, (place + 1L) * plan.Ranges.Count / places);
        return plan.Ranges[(int)Random.Shared.NextInt64(first, end)].AfterId;
    }

    private async Task<KeyRange> SkipSomeRecords(KeyRange slot, long most, CancellationToken cancellation)
    {
        var records = (int)Random.Shared.NextInt64(Math.Clamp(most, 0, MostSkippedRecords) + 1);
        if (records == 0) return slot;
        var skipped = await source.ReadNext(slot, settings.LimitFor(records), cancellation);
        return skipped.Count == 0 ? slot : slot with { AfterId = skipped[^1].Position };
    }
}
