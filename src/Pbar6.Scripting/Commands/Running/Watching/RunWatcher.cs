using System.Diagnostics;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Running.Watching;

public sealed class RunWatcher(TaskStorage storage, RetryPolicy retry, ProgressLog progress, ReportPrinter printer, WatchingPace pace, ICommandOutput output)
{
    public const string Option = "remote";

    public async Task<int> Watch(RunInfo run, CancellationToken cancellation)
    {
        output.Show($"Run {run.Name} is open. The pods in OpenShift do the work, and this computer only watches.");
        try
        {
            return await WatchUntilEnd(run, cancellation);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            output.Show($"Nobody watches any more, but the run goes on. See it with 'status --name {run.Name}', and end it with 'stop --name {run.Name}'.");
            return ExitCode.Stopped;
        }
    }

    private async Task<int> WatchUntilEnd(RunInfo run, CancellationToken cancellation)
    {
        var waiting = Stopwatch.StartNew();
        var hasHelp = false;
        while (true)
        {
            var report = await retry.Run(() => storage.Reports.Create(run.Id, cancellation), cancellation);
            if (!report.Run.IsActive)
            {
                printer.Print(report);
                return ExitCode.For(report.Run.State);
            }
            hasHelp |= report.LiveProcesses > 0;
            if (!hasHelp && waiting.Elapsed > pace.LongestWaitForPods) return GiveUp(run);
            progress.Write(report);
            await Task.Delay(pace.Interval, cancellation);
        }
    }

    private int GiveUp(RunInfo run)
    {
        output.Show($"""
            No pod has started to work on {run.Name}. The run stays open, and a pod takes it as soon as one can. There are three usual reasons:
              The image in OpenShift has no script with exactly this code. Merge it and deploy the new image.
              The pods don't serve this place. Look at 'places' in the Helm values.
              All pods are busy with other runs. Then it starts later by itself.
            Work on it from here with 'run --name {run.Name}', or end it with 'stop --name {run.Name}'.
            """);
        return ExitCode.NeedsDecision;
    }
}
