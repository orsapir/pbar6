using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Execution;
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

    public static IServiceProvider CreateForRun(ReflowScript script, SqlDatabase storage, ExecutionSettings settings, IExecutionObserver observer)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new AssembledScript(script));
        services.AddSingleton(settings);
        services.AddSingleton(observer);
        services.AddSqlTaskStorage(_ => storage);
        services.AddRunExecution();
        return services.BuildServiceProvider(Strict);
    }
}
