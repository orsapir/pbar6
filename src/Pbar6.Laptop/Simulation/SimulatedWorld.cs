using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Laptop.Simulation.Memory;
using Pbar6.Laptop.Sqlite;
using Pbar6.Laptop.Sqlite.Native;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage;
using Pbar6.Sql.Storage.Tables;

namespace Pbar6.Laptop.Simulation;

public sealed class SimulatedWorld : IAsyncDisposable
{
    private static readonly ExecutionSettings SmallSteps = new()
    {
        ParallelBatches = 3,
        TunesItself = false,
        RecordsPerChunk = 25,
        RecordsPerBatch = 5,
        Lease = TimeSpan.FromSeconds(1),
        PollInterval = TimeSpan.FromMilliseconds(5),
        FirstPause = TimeSpan.FromMilliseconds(1),
    };

    private readonly string folder = Directory.CreateTempSubdirectory("pbar6-simulation-").FullName;
    private readonly List<ServiceProvider> processes = [];

    public SimulatedWorld(SimulationSample sample)
    {
        Source = new MemoryRecords(sample.Records.Select(record => (record.Id, record.Fields)));
        Targets = sample.Script.Targets.ToDictionary(target => target.Name, target => target is ISourceBoundTarget ? Source : new MemoryRecords(sample.StoredByTarget[target.Name].Select(record => (record.Key, record.Value))));
        Script = sample.Script with
        {
            Source = new MemorySource(Source),
            Targets = sample.Script.Targets.Select(target => MemoryTarget.CreateLike(target, Targets[target.Name], sample.ExamplesByTopic.GetValueOrDefault(target.Name, []))).ToList(),
        };
        Storage = StartProcess(new SilentObserver()).GetRequiredService<TaskStorage>();
    }

    public ReflowScript Script { get; }

    public MemoryRecords Source { get; }

    public IReadOnlyDictionary<string, MemoryRecords> Targets { get; }

    public TaskStorage Storage { get; }

    public async Task<RunReport> RunToEnd(IExecutionObserver? observer, CancellationToken cancellation, bool keepOldValues = false)
    {
        await TaskTables.ForRuns(ConnectTasks()).Create(cancellation);
        var engine = StartProcess(observer ?? new SilentObserver()).GetRequiredService<ReflowEngine>();
        var run = await engine.WorkOn(await engine.OpenOrJoin(new RunRequest(StartNew: true) { KeepOldValues = keepOldValues, CostIsAccepted = keepOldValues }, cancellation), cancellation);
        return await Storage.Reports.Create(run.Id, cancellation);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var process in processes) await process.DisposeAsync();
        SqliteHandlePool.CloseIdle(folder);
        Directory.Delete(folder, true);
    }

    private SqlDatabase ConnectTasks() => SqliteConnector.Connect(Path.Combine(folder, "tasks.db"));

    private ServiceProvider StartProcess(IExecutionObserver observer)
    {
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton(new AssembledScript(Script)).AddSingleton(SmallSteps).AddSingleton(observer);
        services.AddSqlTaskStorage(_ => ConnectTasks()).AddRunExecution();
        var process = services.BuildServiceProvider();
        processes.Add(process);
        return process;
    }
}
