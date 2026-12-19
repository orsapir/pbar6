using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Web.Monitoring.Views;
using Pbar6.Web.Places;

namespace Pbar6.Web.Monitoring;

public sealed class RunReader(PlaceCatalog places, SharedAnswers answers)
{
    private const int MostRuns = 200;
    private const int MostPoints = 80;
    private const int MostRememberedRuns = 2_000;

    private readonly ConcurrentDictionary<(string Place, long Id), RunOverview> endedRuns = [];

    public Task<IReadOnlyList<RunView>> ReadNewest(string place, CancellationToken cancellation) => answers.Get<IReadOnlyList<RunView>>($"{place}/runs", async () =>
    {
        var runs = await OpenMonitor(place).ListNewest(MostRuns, CancellationToken.None);
        return (await Describe(place, runs)).Select(RunView.Describe).ToList();
    }, cancellation);

    public Task<RunDetails> Read(string place, long runId, Func<string, string?> findVersion, CancellationToken cancellation) => answers.Get($"{place}/runs/{runId}", async () =>
    {
        var monitor = OpenMonitor(place);
        var run = await monitor.Find(runId, CancellationToken.None) ?? throw new UserDecisionNeededException($"There is no run {runId} on {place}.");
        var overview = (await Describe(place, [run])).Single();
        var view = RunView.Describe(overview);
        var items = overview.OpenItems > 0 || !run.Run.IsActive ? (await places.Open(place).GetRequiredService<IRunReports>().Create(runId, CancellationToken.None)).FirstItems : [];
        return new RunDetails(view, await monitor.ListWorkers(runId, CancellationToken.None), items, findVersion(view.Script) is not { } version || version == view.Version);
    }, cancellation);

    public Task<SpeedHistory> ReadSpeed(string place, long runId, CancellationToken cancellation) =>
        answers.Get($"{place}/runs/{runId}/speed", () => OpenMonitor(place).ReadSpeed(runId, MostPoints, CancellationToken.None), cancellation);

    private async Task<IReadOnlyList<RunOverview>> Describe(string place, IReadOnlyList<StartedRun> runs)
    {
        var unknown = runs.Where(run => run.Run.IsActive || !endedRuns.TryGetValue((place, run.Run.Id), out var known) || known.Run != run.Run).ToList();
        var lease = places.Open(place).GetRequiredService<ExecutionSettings>().Lease;
        var described = (await OpenMonitor(place).Describe(unknown, lease, CancellationToken.None)).ToDictionary(overview => overview.Run.Id);
        if (endedRuns.Count > MostRememberedRuns) endedRuns.Clear();
        foreach (var overview in described.Values.Where(overview => !overview.Run.IsActive)) endedRuns[(place, overview.Run.Id)] = overview;
        return runs.Select(run => described.TryGetValue(run.Run.Id, out var fresh) ? fresh : endedRuns[(place, run.Run.Id)]).ToList();
    }

    private IRunMonitor OpenMonitor(string place) => places.Open(place).GetRequiredService<IRunMonitor>();
}
