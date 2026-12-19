using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Tool.Repository.Programs;

public static class ProgramServices
{
    public static IServiceCollection AddRepository(this IServiceCollection services, Func<IServiceProvider, RepositoryFolder> find)
    {
        services.AddSingleton(find);
        services.AddSingleton<ScriptCatalog>();
        services.AddSingleton<ProjectRunner>();
        services.AddSingleton<ScriptFields>();
        return services.AddSingleton<IProgramSource>(provider =>
        {
            var repository = provider.GetRequiredService<RepositoryFolder>();
            return PublishedPrograms.ExistIn(repository) ? new PublishedPrograms(repository) : new BuiltPrograms(repository);
        });
    }
}
