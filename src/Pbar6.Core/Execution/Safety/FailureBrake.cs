using Microsoft.Extensions.Logging;
using Pbar6.Core.Runs.Progress;
using Pbar6.Core.Storage.RunStorage;

namespace Pbar6.Core.Execution.Safety;

public sealed class FailureBrake(IRunReports reports, IRunRepository runs, RunSignal signal, ExecutionSettings settings, ILogger<FailureBrake> logger)
{
    public async Task StopRunWhenScriptIsProbablyWrong(long runId, StepProgress progress, CancellationToken cancellation)
    {
        if (progress.LastOpenItem is not { } lastItem) return;
        var report = await reports.Create(runId, cancellation);
        if (report.OpenItems < settings.OpenRecordsBeforeStop || report.OpenItems * 100 < report.RecordsRead * settings.OpenPercentBeforeStop) return;
        await runs.Stop(runId, $"{report.OpenItems:N0} of {report.RecordsRead:N0} records could not be done, so the script is probably wrong. The last reason: {lastItem.Reason}", cancellation);
        logger.LogError("The run was stopped: {OpenItems} of {RecordsRead} records could not be done. The last reason: {Reason}", report.OpenItems, report.RecordsRead, lastItem.Reason);
        signal.RequestStop();
    }
}
