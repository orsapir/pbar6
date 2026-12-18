using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Checking;

public sealed class ChainInspector(Chain chain, IDifferenceLog log, IFormatMemory formats)
{
    private const int RecordsToLearnFrom = 4_000;

    public async Task<CheckSummary> Inspect(CancellationToken cancellation)
    {
        var found = new List<FoundDifference>();
        foreach (var link in chain.Links) found.AddRange(await InspectFormats(link, cancellation));
        foreach (var step in chain.Steps)
            await foreach (var difference in new StepInspector(step).Inspect(cancellation))
                found.Add(difference);
        await log.Record(chain.Name, found, cancellation);
        var groups = await log.ReadOpenGroups(chain.Name, chain.AllowedDelay, cancellation);
        return new CheckSummary(chain.Name, found.Count, groups);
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
