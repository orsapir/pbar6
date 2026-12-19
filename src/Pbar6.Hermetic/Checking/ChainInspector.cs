using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Checking.Confirming;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Checking;

public sealed class ChainInspector(Chain chain, IDifferenceLog log, IFormatMemory formats, SecondLook secondLook)
{
    private const int RecordsToLearnFrom = 4_000;

    public Task<CheckSummary> InspectNow(CancellationToken cancellation) => Inspect((found, _) => Task.FromResult(found), cancellation);

    public Task<CheckSummary> Inspect(CancellationToken cancellation) => chain.SavesDifferences ? InspectNow(cancellation) : Inspect(secondLook.Confirm, cancellation);

    private async Task<CheckSummary> Inspect(Func<IReadOnlyList<FoundDifference>, CancellationToken, Task<IReadOnlyList<FoundDifference>>> confirm, CancellationToken cancellation)
    {
        var found = await confirm(await Compare(cancellation), cancellation);
        await log.Record(chain.Name, found, cancellation);
        return new CheckSummary(chain.Name, found.Count, await log.ReadOpenGroups(chain.Name, chain.AllowedDelay, cancellation));
    }

    private async Task<IReadOnlyList<FoundDifference>> Compare(CancellationToken cancellation)
    {
        var found = new List<FoundDifference>();
        foreach (var link in chain.Links) found.AddRange(await InspectFormats(link, cancellation));
        foreach (var step in chain.Steps)
            await foreach (var difference in new StepInspector(step).Inspect(cancellation))
                found.Add(difference);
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
