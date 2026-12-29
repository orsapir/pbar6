using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;

namespace Pbar6.Scripting.Commands.Choosing;

public sealed class CommandSelector(IServiceProvider services, IEnumerable<CommandEntry> entries, CommandArguments arguments, ICommandOutput output)
{
    private const string Help = "help";

    public Task<int> Execute(CancellationToken cancellation)
    {
        var name = arguments.CommandName ?? Help;
        var chosen = entries.FirstOrDefault(entry => entry.Name == name) ?? (name == Help ? null : entries.FirstOrDefault(entry => entry.IsFallback));
        if (chosen is not null) return Execute(chosen, cancellation);
        foreach (var entry in entries) output.Show($"  {entry.Name,-12} {entry.Description}");
        return Task.FromResult(name == Help ? ExitCode.Success : ExitCode.Problem);
    }

    private Task<int> Execute(CommandEntry chosen, CancellationToken cancellation)
    {
        var (changesData, mayDelete) = (chosen.NeedsPersonInProduction(arguments), chosen.MayDelete(arguments));
        if (changesData || mayDelete) services.GetRequiredService<PersonGate>().EnsureAllowed(chosen.Name, changesData, mayDelete, chosen.ChangesOnlyOwnTables(arguments));
        if (chosen.GoesOnUntilStopped(arguments)) services.GetRequiredService<PersonGate>().EnsureMayGoOn(chosen.Name);
        return chosen.Create(services).Execute(cancellation);
    }
}
