namespace Pbar6.Scripting.Commands.Choosing;

public sealed record CommandEntry(string Name, string Description, bool IsFallback, Func<CommandArguments, bool> NeedsPersonInProduction, Func<IServiceProvider, ICommand> Create)
{
    public Func<CommandArguments, bool> ChangesOnlyOwnTables { get; init; } = _ => false;

    public Func<CommandArguments, bool> MayDelete { get; init; } = _ => false;

    public Func<CommandArguments, bool> GoesOnUntilStopped { get; init; } = _ => false;
}
