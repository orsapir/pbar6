using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class UiCommand(ProjectRunner runner, RepositoryFolder repository) : INamedCommand
{
    private static readonly string WebProject = Path.Combine("src", "Pbar6.Web", "Pbar6.Web.csproj");

    public static string Name => "ui";

    public static string Description => "Shows the pages of pbar6 on this computer, to work on them. The team uses the deployed ones, see docs/ui.md";

    public Task<int> Execute(CancellationToken cancellation) => runner.Run(Path.Combine(repository.Path, WebProject), []);
}
