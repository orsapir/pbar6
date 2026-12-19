using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Tuning;

namespace Pbar6.Core.Execution.Load;

public sealed class LoadFollower(IEnumerable<ILoadSignals> sources, SpeedGovernor governor, SpeedLimiter limiter, ILogger<LoadFollower> logger, ExecutionSettings settings) : IRunCompanion
{
    public async Task Accompany(CancellationToken cancellation)
    {
        var signals = sources.SelectMany(source => source.FindAll()).ToList();
        if (signals.Count == 0 || settings.MaxRecordsPerSecond is null) return;
        while (true)
        {
            var levels = await Task.WhenAll(signals.Select(signal => ReadSafely(signal, cancellation)));
            var recordsPerSecond = governor.Decide(levels);
            limiter.ChangeTotal(recordsPerSecond);
            logger.LogDebug("The load is {Levels}, so the run may do {RecordsPerSecond} records per second", levels, recordsPerSecond);
            await Task.Delay(settings.LoadInterval, cancellation);
        }
    }

    private async Task<LoadLevel> ReadSafely(ILoadSignal signal, CancellationToken cancellation)
    {
        try
        {
            return await signal.Read(cancellation);
        }
        catch (Exception problem) when (problem is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            logger.LogWarning("The load of {Source} is unknown, so the run goes slowly, or stays paused if it already was: {Problem}", signal.Name, problem.Message);
            return LoadLevel.Unknown;
        }
    }
}
