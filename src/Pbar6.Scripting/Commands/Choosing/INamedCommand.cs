namespace Pbar6.Scripting.Commands.Choosing;

public interface INamedCommand : ICommand
{
    static abstract string Name { get; }

    static abstract string Description { get; }

    static virtual bool NeedsPersonInProduction(CommandArguments arguments) => false;

    static virtual bool GoesOnUntilStopped(CommandArguments arguments) => false;
}
