using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution;
using Pbar6.Core.Runs;
using Pbar6.Core.Storage;

namespace Pbar6.Scripting.Commands.Running;

public sealed class WorkerStopper(TaskStorage storage, ExecutionSettings settings, ILogger<WorkerStopper> logger)
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    public async Task StopAllWorkers(RunInfo run, CancellationToken cancellation)
    {
        await storage.Control.AskWorkersToStop(run.Id, cancellation);
        while (await storage.Workers.CountSeenWithin(run.Id, settings.Lease * 2, cancellation) is var remaining and > 0)
        {
            logger.LogInformation("Waiting until {Processes} processes have stopped", remaining);
            await Task.Delay(PollInterval, cancellation);
        }
    }
}
