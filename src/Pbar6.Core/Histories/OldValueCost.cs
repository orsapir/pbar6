using Pbar6.Core.Problems;
using Pbar6.Core.Runs;

namespace Pbar6.Core.Histories;

public static class OldValueCost
{
    public const string KeepOption = "keep-old-values";
    public const string AcceptOption = "accept-cost";

    private const double BytesPerRecord = 365;
    private const double BytesPerGigabyte = 1_000_000_000;

    public static void EnsureAllowed(bool allowsUndo)
    {
        if (!allowsUndo) throw new UserDecisionNeededException("Undo is turned off here, so no run keeps its old values. Correct the script and run it again. Nothing was started. Only a person can turn undo on, with 'allowUndo' under 'execution' in the settings of this place.");
    }

    public static void EnsureAccepted(RunRequest request, long records, int targets)
    {
        if (!request.KeepOldValues || request.CostIsAccepted) return;
        throw new UserDecisionNeededException($"""
            Keeping the old values is EXPENSIVE. Before each change, pbar6 saves one more row for that record.
            For the {records:N0} records of this run that can be {DescribeSize(records * targets)} in the task database with one changed field, and more with more fields. The run also takes longer, about 15% in a test.
            You need it only to be able to use 'undo'. A small run with '--first 1000' and 'rehearse' find most mistakes for much less.
            To do it anyway, add '--{AcceptOption}'. Nothing was started.
            """);
    }

    public static UserDecisionNeededException ExplainMissing(string runName) => new($"Run {runName} kept no old values, so it can't be undone. Correct the script and run it again. To be able to undo a run, start it with '--{KeepOption}', which is expensive.");

    private static string DescribeSize(long records)
    {
        var gigabytes = records * BytesPerRecord / BytesPerGigabyte;
        return gigabytes >= 1 ? $"about {gigabytes:N0} GB" : $"about {Math.Max(1, gigabytes * 1_000):N0} MB";
    }
}
