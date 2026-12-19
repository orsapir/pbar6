using Pbar6.Kafka.Storing.Capturing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Kafka.Storing;

public sealed class StoreStatusCommand(MessageCapture capture, ICommandOutput output) : INamedCommand
{
    public static string Name => "status";

    public static string Description => "Shows how many messages the table holds, how many still wait in Kafka, and what was lost";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        var status = await capture.ReadStatus(cancellation);
        output.Show($"  {status.Stored,14:N0}  messages in the table");
        output.Show($"  {status.Waiting,14:N0}  wait in Kafka");
        foreach (var gap in status.Gaps) output.Show($"  LOST: partition {gap.Partition}, offsets {gap.From:N0} to {gap.To - 1:N0}. Kafka deleted them before they were copied");
        return status.Gaps.Count == 0 ? ExitCode.Success : ExitCode.NeedsDecision;
    }
}
