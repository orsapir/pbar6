using Pbar6.Core.Runs;

namespace Pbar6.Scripting.Commands.Output;

public sealed class ReportPrinter(ICommandOutput output)
{
    private const int MostItemsShown = 10;

    public void Print(RunReport report)
    {
        var work = report.CountsOf(report.Run.State == RunState.Undone ? RunPhase.Undo : RunPhase.Work);
        output.Show($"Run {report.Run.Name}: {DescribeState(report.Run.State)}");
        if (!report.Run.IsWholeSource) output.Show($"  A small run: only the records up to ID {report.Run.Scope.UpToId}. Start the full one with 'run'.");
        if (!report.Run.Window.IsEverything) output.Show($"  Only records {report.Run.Window}");
        if (report.Run.Reason is not null) output.Show(report.Run.Reason);
        if (report.Run is { KeepsOldValues: true, State: RunState.Passed }) output.Show("  Its old values are kept and need space. 'undo' brings them back, 'forget' deletes them.");
        ShowCount("read", work.Read);
        ShowCount("written", work.Written);
        ShowCount("already right", work.AlreadyRight);
        ShowCount("filtered by the script", work.Filtered);
        ShowCount("missing in a database", work.Missing);
        ShowCount("gone from the source", work.GoneFromSource);
        ShowCount("removed again", work.Removed + report.CountsOf(RunPhase.SweepAfterWork).Removed + report.CountsOf(RunPhase.SweepAfterSecondPass).Removed);
        ShowCount("need a decision", report.OpenItems);
        ShowSecondPass(report);
        foreach (var item in report.FirstItems.Take(MostItemsShown)) output.Show($"  record {item.RecordId} ({item.State}): {item.Reason}");
    }

    private void ShowSecondPass(RunReport report)
    {
        var secondPass = report.CountsOf(RunPhase.SecondPass);
        if (secondPass.Read == 0) return;
        output.Show($"  second pass: {secondPass.Read:N0} records checked again, {secondPass.PutAside:N0} wrong");
        if (secondPass.Written > 0) output.Show($"  LOOK: {secondPass.Written:N0} records were written again in the second pass. Their source changed during the run, or something else wrote into the same fields, for example a reindex job or a pipeline with another rule. The log shows some of them.");
    }

    private void ShowCount(string name, long count)
    {
        if (count > 0) output.Show($"  {count,14:N0}  {name}");
    }

    private static string DescribeState(RunState state) => state switch
    {
        RunState.Passed => "PASSED",
        RunState.NeedsDecision => "NOT FINISHED",
        RunState.Stopped => "STOPPED",
        RunState.Undone => "UNDONE",
        RunState.Forgotten => "FINISHED, its old values were deleted",
        _ => "working",
    };
}
