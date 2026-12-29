using Microsoft.Extensions.DependencyInjection;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Connecting;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Variants;

namespace Pbar6.Scripting.Hosting;

public static class PlatformServices
{
    public static IServiceCollection AddPlatform(this IServiceCollection services)
    {
        services.AddSingleton(_ => SettingsFiles.Load());
        services.AddSingleton(provider => provider.GetRequiredService<LoadedSettings>().Settings);
        services.AddSingleton(provider => provider.GetRequiredService<PlatformSettings>().Execution.ToExecutionSettings());
        services.AddSingleton(provider => VariantChoice.Read(provider.GetRequiredService<CommandArguments>(), ScriptDescription.LoadOfRunningProgram()));
        services.AddSingleton(provider => provider.GetRequiredService<VariantChoice>().Names);
        services.AddSingleton<DataSourceCatalog>();
        services.AddSingleton(_ => new CalculatedNameParts(Modules.FindAll<ICalculatedNamePart>()));
        services.AddSingleton<PlatformConnections>();
        services.AddSingleton<GrafanaConnector>();
        services.AddSingleton<ICommandOutput, LoggedOutput>();
        services.AddSingleton<CommandSelector>();
        services.AddSingleton(_ => CommandStarter.Read(Environment.GetEnvironmentVariable, canAnswer: !Console.IsInputRedirected));
        services.AddSingleton<IPersonWindow, PersonWindow>();
        services.AddSingleton<PersonGate>();
        return services.AddDataSourceTypes();
    }
}
