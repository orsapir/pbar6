using Pbar6.Core.Storage;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Running;

namespace Pbar6.Scripting.Commands.Finishing;

public sealed class AcceptCommand(RunFinder finder, TaskStorage storage, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "accept";

    public static string Description => "Takes responsibility for all open records. Options: --by, --reason";

    public static bool NeedsPersonInProduction(CommandArguments arguments) => true;

    public static bool ChangesOnlyOwnTables(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var run = await finder.Find(cancellation);
        output.Show($"{await storage.Control.AcceptOpenRecords(run.Id, arguments.Require("by"), arguments.Require("reason"), cancellation):N0} records were accepted.");
        if (!run.KeepsOldValues) await storage.Cleaner.DeleteTemporaryValues(run.Id, cancellation);
        return ExitCode.Success;
    }
}
