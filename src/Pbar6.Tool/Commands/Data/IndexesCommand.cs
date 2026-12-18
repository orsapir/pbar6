using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Tool.Commands.Data;

public sealed class IndexesCommand(PlatformConnections connections, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "indexes";

    public static string Description => "Shows the real indices behind a name: pbar6 indexes orders";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var family = await connections.ConnectIndex(arguments.RequireWord(0, "the name of an index in the settings")).Family.ReadNow(cancellation);
        foreach (var index in family.Readable) output.Show($"  {index,-40} readable{(family.NextByCurrent.TryGetValue(index, out var next) ? $", will be replaced by {next}" : "")}");
        foreach (var index in family.Replaced) output.Show($"  {index,-40} replaced, not readable any more");
        return ExitCode.Success;
    }
}
