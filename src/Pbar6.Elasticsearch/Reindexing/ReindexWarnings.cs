using Pbar6.Elasticsearch.Indices;

namespace Pbar6.Elasticsearch.Reindexing;

public sealed class ReindexWarnings(string name, ElasticsearchIndex index)
{
    public async Task<IReadOnlyList<string>> Find(CancellationToken cancellation)
    {
        var family = await index.Family.ReadNow(cancellation);
        var warnings = family.NextByCurrent.Select(pair => DescribeRunningReindex(pair.Key, pair.Value)).ToList();
        foreach (var replaced in family.Replaced)
            if (await IsEmpty(replaced, cancellation)) warnings.Add($"{replaced} is empty and no longer readable. A late write probably brought it back after the reindex job deleted it. It can be deleted.");
        return warnings;
    }

    private string DescribeRunningReindex(string current, string next) =>
        !index.Schemas.Knows(next)
            ? $"A reindex from {current} to {next} is running. {index.Schemas.DescribeUnknownVersion(next)} Do it before the switch, because pbar6 does not touch an index whose schema it does not know."
            : $"A reindex from {current} to {next} is running.{(index.Follower.WritesToNextIndex ? "" : " This script writes only to the old index.")} Equal counts do not prove equal data, so before the switch run: pbar compare {current} {next} --index {name} --on PLACE";

    private async Task<bool> IsEmpty(string candidate, CancellationToken cancellation)
    {
        await index.Client.Refresh(candidate, cancellation);
        return (await index.Client.Get($"{candidate}/_count", cancellation))["count"]!.GetValue<long>() == 0;
    }
}
