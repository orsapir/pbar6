using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Storage.Tables;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class CheckCommand(HermeticSchema schema, ChainInspector inspector, SummaryPrinter printer) : INamedCommand
{
    public static string Name => "check";

    public static string Description => "Compares everything once";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        await schema.EnsureCreated(cancellation);
        var summary = await inspector.Inspect(cancellation);
        printer.Print(summary);
        return summary.IsHermetic ? ExitCode.Success : ExitCode.NeedsDecision;
    }
}
