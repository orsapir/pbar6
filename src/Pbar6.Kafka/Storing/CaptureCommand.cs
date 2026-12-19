using Pbar6.Kafka.Storing.Capturing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Kafka.Storing;

public sealed class CaptureCommand(MessageCapture capture, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    public static string Name => "capture";

    public static string Description => "Copies every new message into the table, until it is stopped. Options: --once stops when all messages of now are copied";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var copied = await capture.Run(arguments.Has("once"), cancellation);
        output.Show($"{copied:N0} messages were copied.");
        return ExitCode.Success;
    }
}
