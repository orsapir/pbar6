using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Scripting.Commands.Choosing;

public static class CommandRegistration
{
    public static IServiceCollection AddCommand<TCommand>(this IServiceCollection services) where TCommand : class, INamedCommand => services.AddCommand<TCommand>(isFallback: false);

    public static IServiceCollection AddFallbackCommand<TCommand>(this IServiceCollection services) where TCommand : class, INamedCommand => services.AddCommand<TCommand>(isFallback: true);

    private static IServiceCollection AddCommand<TCommand>(this IServiceCollection services, bool isFallback) where TCommand : class, INamedCommand =>
        services.AddTransient<TCommand>().AddSingleton(new CommandEntry(TCommand.Name, TCommand.Description, isFallback, TCommand.NeedsPersonInProduction, provider => provider.GetRequiredService<TCommand>()) { ChangesOnlyOwnTables = TCommand.ChangesOnlyOwnTables, MayDelete = TCommand.MayDelete, GoesOnUntilStopped = TCommand.GoesOnUntilStopped });
}
