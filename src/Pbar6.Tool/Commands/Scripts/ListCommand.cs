using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Scripts;

public sealed class ListCommand(ScriptCatalog catalog, ICommandOutput output) : INamedCommand
{
    public static string Name => "list";

    public static string Description => "Shows every script in the repository";

    public Task<int> Execute(CancellationToken cancellation)
    {
        foreach (var script in catalog.FindAll())
        {
            var description = script.Description;
            output.Show($"  {script.Name,-28} {description?.Description}  ({description?.Owner})");
            if (description?.Variants is { Count: > 0 } variants) output.Show($"  {"",-28} variants: {string.Join(", ", variants.Keys)}");
        }
        return Task.FromResult(ExitCode.Success);
    }
}
