using Microsoft.Extensions.DependencyInjection;
using Pbar6.Laptop.Simulation;
using Pbar6.Laptop.Simulation.Probing;
using Pbar6.Laptop.Simulation.Scenarios;
using Pbar6.Laptop.Sqlite;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Scripting.Hosting;

namespace Pbar6.Laptop;

public sealed class LaptopModule : IDataSourceModule, IScriptCommandModule
{
    public void Register(IServiceCollection services) => services.AddSingleton<IDataSourceType, SqliteType>();

    public void RegisterCommands(IServiceCollection services)
    {
        services.AddSingleton<SampleTaker>();
        services.AddSingleton<ValueProber>();
        services.AddSingleton<IScenario, NormalRun>();
        services.AddSingleton<IScenario, RunTwice>();
        services.AddSingleton<IScenario, UndoneRun>();
        services.AddSingleton<IScenario, DyingWorker>();
        services.AddSingleton<IScenario, LiveChanges>();
        services.AddSingleton<IScenario, MissingRecords>();
        services.AddCommand<SimulateCommand>();
    }
}
