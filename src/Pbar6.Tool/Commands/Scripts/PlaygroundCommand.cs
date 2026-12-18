using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class PlaygroundCommand(ProjectRunner runner, RepositoryFolder repository, CommandArguments arguments) : INamedCommand
{
    private static readonly string ServerProject = Path.Combine("src", "Pbar6.LaptopServer", "Pbar6.LaptopServer.csproj");

    public static string Name => "playground";

    public static string Description => "Starts databases with made-up orders to try scripts on: pbar6 playground 100000 [--real]";

    public Task<int> Execute(CancellationToken cancellation) => runner.Run(Path.Combine(repository.Path, ServerProject), arguments.AllAfterCommand);
}
