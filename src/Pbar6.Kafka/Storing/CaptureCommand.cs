using Pbar6.Kafka.Storing.Capturing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Kafka.Storing;

public sealed class CaptureCommand(MessageCapture capture, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const string OnceOption = "once";

    public static string Name => "capture";

    public static string Description => "Copies every new message into the table, until it is stopped. Options: --once stops when all messages of now are copied";

    public static bool GoesOnUntilStopped(CommandArguments arguments) => !arguments.Has(OnceOption);

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var copied = await capture.Run(arguments.Has(OnceOption), cancellation);
        output.Show($"{copied:N0} messages were copied.");
        return cancellation.IsCancellationRequested ? ExitCode.Stopped : ExitCode.Success;
    }
}
