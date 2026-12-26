using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Checking;

public sealed class ChainInspector(Chain chain, IDifferenceLog log, IFormatMemory formats, SecondLook secondLook, Func<CancellationToken, Task<Chain>>? choose = null)
{
    private const int RecordsToLearnFrom = 4_000;

    public Task<CheckSummary> InspectNow(CancellationToken cancellation) => Inspect((found, _) => Task.FromResult(found), cancellation);

    public Task<CheckSummary> Inspect(CancellationToken cancellation) => chain.SavesDifferences ? InspectNow(cancellation) : Inspect(secondLook.Confirm, cancellation);

    private async Task<CheckSummary> Inspect(Func<IReadOnlyList<FoundDifference>, CancellationToken, Task<IReadOnlyList<FoundDifference>>> confirm, CancellationToken cancellation)
    {
        var listed = new Dictionary<string, long>();
        var found = await confirm(await Compare(listed, cancellation), cancellation);
        await log.Record(chain.Name, found, cancellation);
        return new CheckSummary(chain.Name, found.Count, await log.ReadOpenGroups(chain.Name, chain.AllowedDelay, cancellation)) { Listed = listed.Select(source => new ListedRecords(source.Key, source.Value)).ToList() };
    }

    private async Task<IReadOnlyList<FoundDifference>> Compare(Dictionary<string, long> listed, CancellationToken cancellation)
    {
        var found = new List<FoundDifference>();
        var chosen = choose is null ? chain : await choose(cancellation);
        foreach (var link in chosen.Links) found.AddRange(await InspectFormats(link, cancellation));
        foreach (var step in chosen.Steps)
        {
            var inspector = new StepInspector(step);
            await foreach (var difference in inspector.Inspect(cancellation)) found.Add(difference);
            foreach (var (source, count) in inspector.Listed) listed[source] = count;
        }
        return found;
    }

    private async Task<IReadOnlyList<FoundDifference>> InspectFormats(ChainLink link, CancellationToken cancellation)
    {
        if (link.Listable is not { } records) return [];
        var inspector = new LinkFormatInspector(link.Name, records);
        if (await formats.Find(chain.Name, link.Name, cancellation) is { } known) return await inspector.FindUnknownFormats(known, cancellation);
        await formats.Save(chain.Name, link.Name, await inspector.Learn(RecordsToLearnFrom, cancellation), cancellation);
        return [];
    }
}
