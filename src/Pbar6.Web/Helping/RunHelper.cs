using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Tool.Repository;
using Pbar6.Web.Hosting;
using Pbar6.Web.Jobs.Running;
using Pbar6.Web.Monitoring.Views;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Places;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Helping;

public sealed class RunHelper(PlaceCatalog places, RunReader runs, ScriptCatalog scripts, ScriptVersions versions, JobRunner runner, WebSettings settings, ILogger<RunHelper> logger) : BackgroundService
{
    private static readonly TimeSpan TimeBetweenLooks = TimeSpan.FromSeconds(5);

    private readonly RunsInHand runsInHand = new(versions.Find);

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => settings.HelpsRuns && settings.OnlyScript is null
        ? Task.WhenAll(HelpAgainAndAgain(onlyWithoutHelp: false, stoppingToken), HelpAgainAndAgain(onlyWithoutHelp: true, stoppingToken))
        : Task.CompletedTask;

    private async Task HelpAgainAndAgain(bool onlyWithoutHelp, CancellationToken stopping)
    {
        try
        {
            while (true)
            {
                foreach (var place in places.ReadAll().Where(place => place.Problem is null)) await HelpSafely(place.Name, onlyWithoutHelp, stopping);
                await Task.Delay(TimeBetweenLooks, stopping);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
        }
    }

    private async Task HelpSafely(string place, bool onlyWithoutHelp, CancellationToken cancellation)
    {
        try
        {
            if (runsInHand.Take(place, await runs.ReadNewest(place, cancellation), onlyWithoutHelp) is { } run) await Help(place, run, cancellation);
        }
        catch (Exception problem) when (problem is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            logger.LogWarning("The runs of {Place} could not be looked at: {Problem}", place, problem.Message);
        }
    }

    private async Task Help(string place, RunView run, CancellationToken cancellation)
    {
        try
        {
            logger.LogInformation("Helping run {Run} on {Place}", run.Name, place);
            var program = new JobProgram(scripts.Get(run.Script).ProjectPath, ["run", "--name", run.Name, .. RunningScript.Parse(run.ScriptName).Words], place) { LogFormat = LoggingSettings.JsonFormat };
            await runner.Run(program, (text, isProblem) => ProgramLogLine.Read(text, isProblem).WriteTo(logger, run.Name), cancellation);
        }
        finally
        {
            runsInHand.Release(place, run);
        }
    }
}
