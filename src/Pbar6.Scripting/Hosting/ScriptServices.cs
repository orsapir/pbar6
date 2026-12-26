using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution;
using Pbar6.Core.Records.Reading;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Previewing;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Commands.Running.Starting;
using Pbar6.Scripting.Commands.Running.Watching;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Connecting;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Flows;
using Pbar6.Scripting.Variants;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage;

namespace Pbar6.Scripting.Hosting;

public static class ScriptServices
{
    public static IServiceCollection AddScript<TRow>(this IServiceCollection services, FlowDefinition<TRow> definition) where TRow : class
    {
        services.AddSingleton(provider => ScriptIdentity.OfRunningProgram(provider.GetRequiredService<VariantChoice>().Name));
        services.AddSingleton(provider => TimeWindowChoice.Read(provider.GetRequiredService<CommandArguments>()));
        services.AddSingleton<ScriptAssembler>();
        services.AddSingleton(provider => provider.GetRequiredService<ScriptAssembler>().Assemble(definition).During(provider.GetRequiredService<TimeWindow>()));
        services.AddSingleton<ILoadSignals, GrafanaLoadSignals>();
        services.AddRunExecution();
        return services.AddTaskStorage().AddScriptCommands();
    }

    public static IServiceCollection AddTaskStorage(this IServiceCollection services) =>
        services.AddSqlTaskStorage(provider => provider.GetRequiredService<DataSourceCatalog>().ConnectExactly<SqlDatabase>(provider.GetRequiredService<PlatformSettings>().TaskStorage));

    private static IServiceCollection AddScriptCommands(this IServiceCollection services)
    {
        services.AddSingleton<RunFinder>();
        services.AddSingleton<ProductionGate>();
        services.AddSingleton<RunWorker>();
        services.AddSingleton<RunStarter>();
        services.AddSingleton<DeployAdvice>();
        services.AddSingleton<RunWatcher>();
        services.AddSingleton<ProgressLog>();
        services.AddSingleton(WatchingPace.Usual);
        services.AddSingleton<FullWay>();
        services.AddSingleton<WorkerStopper>();
        services.AddSingleton<ReportPrinter>();
        services.AddSingleton<RehearsalPrinter>();
        services.AddCommand<FieldsCommand>();
        services.AddCommand<TryCommand>();
        services.AddCommand<RehearseCommand>();
        services.AddCommand<RunCommand>();
        services.AddCommand<StatusCommand>();
        services.AddCommand<StopCommand>();
        services.AddCommand<ContinueCommand>();
        services.AddCommand<RetryCommand>();
        services.AddCommand<AcceptCommand>();
        services.AddCommand<UpdateCommand>();
        services.AddCommand<UndoCommand>();
        services.AddCommand<ForgetCommand>();
        foreach (var module in Modules.FindAll<IScriptCommandModule>()) module.RegisterCommands(services);
        return services;
    }
}
