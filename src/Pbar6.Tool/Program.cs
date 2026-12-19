using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Hosting;
using Pbar6.Tool;
using Pbar6.Tool.Commands.Data;
using Pbar6.Tool.Commands.Scripts;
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
    services.AddFallbackCommand<RunScriptCommand>();
}, new LoggingSettings());
