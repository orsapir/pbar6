using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Hosting.Logs;
using Pbar6.Scripting.Hosting;
using Pbar6.Tool.Repository;
using Pbar6.Web.Jobs;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Places;
using Pbar6.Web.Schedules;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Hosting;

public static class WebProgram
{
    private const string PagesFolder = "wwwroot";

    public static WebApplication Create(RepositoryFolder repository, WebSettings settings)
    {
        var builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory, WebRootPath = Path.Combine(AppContext.BaseDirectory, PagesFolder) });
        builder.WebHost.UseKestrelCore().ConfigureKestrel(server =>
        {
            server.AddServerHeader = false;
            if (settings.IsDeployed) server.ListenAnyIP(settings.Port);
            else server.ListenLocalhost(settings.Port);
        });
        builder.Logging.AddPbar6Logging(new LoggingSettings { Format = settings.IsDeployed ? LoggingSettings.JsonFormat : new LoggingSettings().Format });
        builder.Services.AddRoutingCore();
        builder.Services.AddWeb(repository, settings);
        var application = builder.Build();
        application.UseRouting();
        application.MapGet("/healthy", () => "healthy");
        if (settings.ShowsPages) MapPages(application);
        return application;
    }

    private static void MapPages(WebApplication application)
    {
        application.UseMiddleware<ProblemMiddleware>();
        application.UseMiddleware<SafetyMiddleware>();
        application.UseDefaultFiles();
        application.UseStaticFiles();
        application.MapPlaces();
        application.MapRuns();
        application.MapScripts();
        application.MapJobs();
        application.MapSchedules();
        application.UseEndpoints(_ => { });
    }
}
