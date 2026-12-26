using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Hosting;
using Pbar6.Tool;
using Pbar6.Tool.Commands.Data;
using Pbar6.Tool.Commands.Deploying;
using Pbar6.Tool.Commands.Scripts;
using Pbar6.Tool.Deploying;
using Pbar6.Tool.Deploying.Outside;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;
using Pbar6.Tool.Templates;
using Pbar6.Tool.Templates.Tables;

var choice = PlaceChoice.Read(args);
if (choice.Place is not null) Environment.SetEnvironmentVariable(SettingsFiles.PlaceVariable, choice.Place);

return await CommandHost.Run([.. choice.OtherWords], services =>
{
    services.AddRepository(_ => RepositoryFolder.Find(Environment.CurrentDirectory));
    services.AddSingleton<TableDescriber>();
    services.AddSingleton<ScriptTemplates>();
    services.AddSingleton<ComparisonPrinter>();
    services.AddSingleton<ICluster, OpenShiftCluster>();
    services.AddSingleton<IScriptImages, ScriptImages>();
    services.AddSingleton(provider => new CommittedCode(provider.GetRequiredService<RepositoryFolder>(), Environment.GetEnvironmentVariable));
    services.AddSingleton(TimeProvider.System);
    services.AddSingleton(provider => new FirstResult(provider.GetRequiredService<ICluster>(), provider.GetRequiredService<ICommandOutput>(), TimeSpan.FromSeconds(2)));
    services.AddCommand<ListCommand>();
    services.AddCommand<NewCommand>();
    services.AddCommand<CheckCommand>();
    services.AddCommand<FieldsCommand>();
    services.AddCommand<SourcesCommand>();
    services.AddCommand<InitCommand>();
    services.AddCommand<SettingsCommand>();
    services.AddCommand<IndexesCommand>();
    services.AddCommand<CompareCommand>();
    services.AddCommand<PanelsCommand>();
    services.AddCommand<PlaygroundCommand>();
    services.AddCommand<UiCommand>();
    services.AddCommand<DeployCommand>();
    services.AddFallbackCommand<RunScriptCommand>();
}, new LoggingSettings());
