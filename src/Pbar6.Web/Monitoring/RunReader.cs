using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Web.Places;

namespace Pbar6.Web.Monitoring;

public sealed class RunReader(PlaceCatalog places)
{
    private const int MostRuns = 60;
    private const int MostPoints = 80;

    public async Task<IReadOnlyList<RunView>> ReadNewest(string place, CancellationToken cancellation)
    {
        var services = places.Open(place);
        return (await services.GetRequiredService<IRunMonitor>().ListNewest(MostRuns, FindLease(services), cancellation)).Select(RunView.From).ToList();
    }

    public async Task<RunDetails> Read(string place, long runId, Func<string, string?> findVersion, CancellationToken cancellation)
    {
        var services = places.Open(place);
        var monitor = services.GetRequiredService<IRunMonitor>();
        var overview = await monitor.Find(runId, FindLease(services), cancellation) ?? throw new UserDecisionNeededException($"There is no run {runId} on {place}.");
        var view = RunView.From(overview);
        var report = overview.OpenItems > 0 || overview.Run.State != Core.Runs.RunState.Running ? await services.GetRequiredService<IRunReports>().Create(runId, cancellation) : null;
        return new RunDetails(view, await monitor.ListWorkers(runId, cancellation), report?.FirstItems ?? [], findVersion(view.Script) is not { } version || version == view.Version);
    }

    public Task<SpeedHistory> ReadSpeed(string place, long runId, CancellationToken cancellation) =>
        places.Open(place).GetRequiredService<IRunMonitor>().ReadSpeed(runId, MostPoints, cancellation);

    private static TimeSpan FindLease(IServiceProvider services) => services.GetRequiredService<ExecutionSettings>().Lease;
}
