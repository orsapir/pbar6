using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Execution.Observing;
using Pbar6.Core.Scripts;
using Pbar6.Core.Storage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage;

namespace Pbar6.Tests.World;

public static class TestServices
{
    private static readonly ServiceProviderOptions Strict = new() { ValidateOnBuild = true, ValidateScopes = true };

    public static TaskStorage CreateStorage(SqlDatabase database) => new ServiceCollection().AddSqlTaskStorage(_ => database).BuildServiceProvider(Strict).GetRequiredService<TaskStorage>();

    public static IServiceProvider CreateForRun(AssembledScript script, SqlDatabase storage, ExecutionSettings settings, IExecutionObserver observer, ILoadSignals? load = null, ILoggerProvider? log = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => { if (log is not null) logging.AddProvider(log); });
        services.AddSingleton(script);
        services.AddSingleton(settings);
        services.AddSingleton(observer);
        if (load is not null) services.AddSingleton(load);
        services.AddSqlTaskStorage(_ => storage);
        services.AddRunExecution();
        return services.BuildServiceProvider(Strict);
    }
}
