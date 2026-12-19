using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Core.Runs.Monitoring;
using Pbar6.Core.Runs;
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

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.HelpsRuns) return;
        try
        {
            while (true)
            {
                foreach (var place in places.ReadAll().Where(place => place.Problem is null)) await HelpSafely(place.Name, stoppingToken);
                await Task.Delay(TimeBetweenLooks, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task HelpSafely(string place, CancellationToken cancellation)
    {
        try
        {
            if (Choose(await runs.ReadNewest(place, cancellation)) is { } run) await Help(place, run, cancellation);
        }
        catch (Exception problem) when (problem is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            logger.LogWarning("The runs of {Place} could not be looked at: {Problem}", place, problem.Message);
        }
    }

    private RunView? Choose(IEnumerable<RunView> newest) => newest
        .Where(run => run.State == RunState.Running && versions.Find(run.Script) == run.Version)
        .OrderBy(run => run.LiveProcesses)
        .FirstOrDefault();

    private async Task Help(string place, RunView run, CancellationToken cancellation)
    {
        logger.LogInformation("Helping run {Run} on {Place}", run.Name, place);
        var program = new JobProgram(scripts.Get(run.Script).ProjectPath, ["run", "--name", run.Name, .. RunningScript.Parse(run.ScriptName).Words], place) { LogFormat = LoggingSettings.JsonFormat };
        await runner.Run(program, (text, isProblem) => ProgramLogLine.Read(text, isProblem).WriteTo(logger, run.Name), cancellation);
    }
}
