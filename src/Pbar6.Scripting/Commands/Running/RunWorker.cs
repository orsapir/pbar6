using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running.Watching;

namespace Pbar6.Scripting.Commands.Running;

public sealed class RunWorker(ReflowEngine engine, AssembledScript assembled, TaskStorage storage, ReportPrinter printer, ProgressLog progress, RunWatcher watcher, CommandArguments arguments, ICommandOutput output, ILogger<RunWorker> logger)
{
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(5);

    public async Task<int> WorkAndReport(long runId, CancellationToken cancellation)
    {
        var run = await storage.Runs.Get(runId, cancellation);
        if (arguments.Has(RunWatcher.Option)) return await watcher.Watch(run, cancellation);
        var stopwatch = Stopwatch.StartNew();
        using var finished = new CancellationTokenSource();
        var showing = ShowProgress(run, finished.Token);
        try
        {
            if (run.IsActive) run = await engine.WorkOn(run, cancellation);
        }
        finally
        {
            await finished.CancelAsync();
            await showing;
        }
        printer.Print(await storage.Reports.Create(run.Id, CancellationToken.None));
        await ShowWarnings();
        output.Show($"  {stopwatch.Elapsed.TotalSeconds:N1} seconds in this process");
        return ExitCode.For(run.State);
    }

    private async Task ShowWarnings()
    {
        foreach (var target in assembled.Script.Targets.OfType<IWarningSource>())
            foreach (var warning in await target.FindWarnings(CancellationToken.None)) logger.LogWarning("{Warning}", warning);
    }

    private async Task ShowProgress(RunInfo run, CancellationToken cancellation)
    {
        try
        {
            while (true)
            {
                await Task.Delay(ProgressInterval, cancellation);
                progress.Write(await storage.Reports.Create(run.Id, cancellation));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
