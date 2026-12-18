using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Scripting.Commands.Running;

public sealed class StatusCommand(RunFinder finder, TaskStorage storage, ReportPrinter printer) : INamedCommand
{
    public static string Name => "status";

    public static string Description => "Shows the newest run. Options: --name";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        printer.Print(await storage.Reports.Create((await finder.Find(cancellation)).Id, cancellation));
        return ExitCode.Success;
    }
}
