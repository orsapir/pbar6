using Pbar6.Core.Execution.Safety;

namespace Pbar6.Scripting.Commands.Choosing;

public interface INamedCommand : ICommand
{
    static abstract string Name { get; }

    static abstract string Description { get; }

    static virtual bool NeedsPersonInProduction(CommandArguments arguments) => false;

    static virtual bool ChangesOnlyOwnTables(CommandArguments arguments) => false;

    static virtual bool MayDelete(CommandArguments arguments) => arguments.Has(DeletePermission.Option);

    static virtual bool GoesOnUntilStopped(CommandArguments arguments) => false;
}
