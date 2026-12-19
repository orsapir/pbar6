using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class TraceCommand(Chain chain, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "trace";

    public static string Description => "Shows one record in every source. Options: --id";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var id = arguments.Require("id");
        foreach (var link in chain.Links)
        {
            var record = (await link.Records.ReadByIds([id], cancellation)).SingleOrDefault();
            output.Show($"{link.Name}: {(record is null ? "not there" : record.Fields.ToReadableText())}");
        }
        foreach (var step in chain.Steps)
            foreach (var difference in await new StepInspector(step).InspectRecord(id, cancellation))
                output.Show($"  {difference.Step}: {difference.Field}, {difference.Pattern}, {difference.Left} | {difference.Right}");
        return ExitCode.Success;
    }
}
