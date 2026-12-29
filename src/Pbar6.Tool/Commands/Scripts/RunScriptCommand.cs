using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class RunScriptCommand(ScriptCatalog catalog, ProjectRunner runner, CommandArguments arguments) : INamedCommand
{
    public static string Name => "SCRIPT";

    public static string Description => "Runs a command of a script: pbar orders-details try [--on PLACE] [--variant NAME] [--use SOURCE=OTHER]";

    public static bool MayDelete(CommandArguments arguments) => false;

    public Task<int> Execute(CancellationToken cancellation) => runner.Run(catalog.Get(arguments.CommandName!).ProjectPath, arguments.AllAfterCommand);
}
