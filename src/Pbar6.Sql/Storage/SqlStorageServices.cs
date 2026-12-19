using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Storage;
using Pbar6.Core.Storage.RunStorage;
using Pbar6.Core.Storage.WorkStorage;
using Pbar6.Sql.Access;
using Pbar6.Sql.Storage.RunTables;
using Pbar6.Sql.Storage.WorkTables;

namespace Pbar6.Sql.Storage;

public static class SqlStorageServices
{
    public static IServiceCollection AddSqlTaskStorage(this IServiceCollection services, Func<IServiceProvider, SqlDatabase> connect)
    {
        services.AddSingleton(provider => new TaskDatabase(connect(provider)));
        services.AddSingleton<IStorageSchema>(provider => new SqlStorageSchema(FindDatabase(provider)));
        services.AddSingleton<IRunRepository>(provider => new SqlRunRepository(FindDatabase(provider)));
        services.AddSingleton<IRunControl>(provider => new SqlRunControl(FindDatabase(provider)));
        services.AddSingleton<IRunReports>(provider => new SqlRunReports(FindDatabase(provider), provider.GetRequiredService<IRunRepository>()));
        services.AddSingleton<IRunMonitor>(provider => new SqlRunMonitor(FindDatabase(provider)));
        services.AddSingleton<IChunkQueue>(provider => new SqlChunkQueue(FindDatabase(provider)));
        services.AddSingleton<IWorkerRegistry>(provider => new SqlWorkerRegistry(FindDatabase(provider)));
        services.AddSingleton<IHistoryRepository>(provider => new SqlHistoryRepository(FindDatabase(provider)));
        services.AddSingleton<IAnswerMemory>(provider => new SqlAnswerMemory(FindDatabase(provider)));
        services.AddSingleton<ISentMessages>(provider => new SqlSentMessages(FindDatabase(provider)));
        services.AddSingleton<IRunCleaner>(provider => new SqlRunCleaner(FindDatabase(provider)));
        return services.AddSingleton<TaskStorage>();
    }

    private static SqlDatabase FindDatabase(IServiceProvider provider) => provider.GetRequiredService<TaskDatabase>().Database;
}
