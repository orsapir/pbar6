using Pbar6.Hermetic.Alerting;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class WatchCommand(AlertingCheck check, CommandArguments arguments) : INamedCommand
{
    private const int DefaultMinutes = 5;

    public static string Name => "watch";

    public static string Description => "Compares again and again, until it is stopped. It needs a time range: --last-hours, or --from and --until, or --everything. Options: --minutes, --accept-size";

    public static bool GoesOnUntilStopped(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var interval = TimeSpan.FromMinutes(arguments.FindNumber("minutes") ?? DefaultMinutes);
        while (!cancellation.IsCancellationRequested)
        {
            await check.Run(cancellation);
            await Task.Delay(interval, cancellation);
        }
        return ExitCode.Stopped;
    }
}
