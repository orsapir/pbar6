using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Web.Hosting;
using Pbar6.Web.Places;
using Pbar6.Web.Schedules;

namespace Pbar6.Web.Helping;

public sealed class ScheduleStarter(PlaceCatalog places, ScheduleWorker schedules, WebSettings settings, ILogger<ScheduleStarter> logger) : BackgroundService
{
    private const int Lanes = 2;

    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromSeconds(5);

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => settings.HelpsRuns ? Task.WhenAll(Enumerable.Range(0, Lanes).Select(_ => StartAgainAndAgain(stoppingToken))) : Task.CompletedTask;

    private async Task StartAgainAndAgain(CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            foreach (var place in places.ReadAll().Where(place => place.Problem is null)) await StartSafely(place.Name, stopping);
            await Task.Delay(TimeBetweenLooks, stopping).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    private async Task StartSafely(string place, CancellationToken stopping)
    {
        try
        {
            while (!stopping.IsCancellationRequested && await schedules.WorkOnNext(place, stopping)) { }
        }
        catch (Exception problem) when (problem is not OperationCanceledException || !stopping.IsCancellationRequested)
        {
            logger.LogWarning("The schedules of {Place} could not be looked at: {Problem}", place, problem.Message);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
