using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Pbar6.Tool.Repository.Programs;
using Pbar6.Tool.Repository;
using Pbar6.Web.Commands;
using Pbar6.Web.Helping;
using Pbar6.Web.Jobs.Running;
using Pbar6.Web.Jobs;
using Pbar6.Web.Monitoring;
using Pbar6.Web.Places;
using Pbar6.Web.Schedules.Storage;
using Pbar6.Web.Schedules;
using Pbar6.Web.Scripts.Drafts;
using Pbar6.Web.Scripts.Requests;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Hosting;

public static class WebServices
{
    public static IServiceCollection AddWeb(this IServiceCollection services, RepositoryFolder repository, WebSettings settings)
    {
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
        services.AddSingleton(settings);
        services.TryAddSingleton(TimeProvider.System);
        services.AddRepository(_ => repository);
        services.AddSingleton<CommandCatalog>();
        services.AddSingleton<PlaceCatalog>();
        services.AddSingleton<ScriptLibrary>();
        services.AddSingleton<ScriptVersions>();
        services.AddSingleton<DraftWriter>();
        services.AddSingleton<MergeRequestWriter>();
        services.AddSingleton<SharedAnswers>();
        services.AddSingleton<RunReader>();
        services.AddSingleton<ScheduleStores>();
        services.AddSingleton<ScheduleBook>();
        services.AddSingleton<ScheduleWorker>();
        services.AddSingleton<JobPlanner>();
        services.AddSingleton<JobRunner>();
        services.AddSingleton<JobCatalog>();
        services.AddHostedService(provider => provider.GetRequiredService<JobCatalog>());
        services.AddHostedService<ScheduleStarter>();
        return services.AddHostedService<RunHelper>();
    }
}
