using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Hermetic.Commands.Judging;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class SummaryPrinter(ICommandOutput output)
{
    public void Print(CheckSummary summary)
    {
        output.Show(summary.IsHermetic ? $"{summary.Chain}: HERMETIC" : $"{summary.Chain}: {summary.OpenGroups.Count} {(summary.OpenGroups.Count == 1 ? "kind" : "kinds")} of differences");
        foreach (var group in summary.OpenGroups)
        {
            output.Show($"  [{group.Id}] {group.Step}: {group.Field}, {group.Pattern}, {group.Records:N0} records, since {group.Since:u}");
            output.Show($"             for example {group.ExampleId}: {group.ExampleLeft} | {group.ExampleRight}");
            if (group.ProposedVerdict is not null) output.Show($"             proposed: {group.ProposedVerdict}, {group.ProposedReason}");
        }
    }
}
