using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Safety;
using Pbar6.Kafka.Connecting;

namespace Pbar6.Kafka.Storing.Capturing;

public sealed class MessageCollector(string clusterName, IConsumer<byte[], byte[]> consumer, PartitionPositions positions, ILogger logger)
{
    private const int MostMessagesAtOnce = 2_000;
    private static readonly TimeSpan LongestCollecting = TimeSpan.FromMilliseconds(500);

    public async Task<IReadOnlyList<ConsumeResult<byte[], byte[]>>> Collect(CancellationToken cancellation)
    {
        var messages = new List<ConsumeResult<byte[], byte[]>>();
        var collecting = Stopwatch.StartNew();
        while (messages.Count < MostMessagesAtOnce && collecting.Elapsed < LongestCollecting)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var longestWait = LongestCollecting - collecting.Elapsed;
                if (KafkaProblems.Translate(clusterName, () => Consume(longestWait > TimeSpan.Zero ? longestWait : TimeSpan.Zero)) is not { } found) break;
                if (found.IsPartitionEOF) positions.MarkEnd(found.Partition.Value);
                else messages.Add(found);
            }
            catch (OffsetGoneException gone)
            {
                messages.RemoveAll(message => message.Partition.Value == gone.Partition);
                await positions.ReadAgain(consumer, gone.Partition, cancellation);
            }
            catch (Exception problem) when (RetryPolicy.IsTransient(problem))
            {
                logger.LogWarning("{Problem}", problem.Message);
                break;
            }
        }
        return messages;
    }

    private ConsumeResult<byte[], byte[]>? Consume(TimeSpan longestWait)
    {
        try
        {
            return consumer.Consume(longestWait);
        }
        catch (ConsumeException problem) when (problem.Error.Code is ErrorCode.Local_AutoOffsetReset or ErrorCode.OffsetOutOfRange)
        {
            throw new OffsetGoneException(problem.ConsumerRecord.Partition.Value);
        }
    }
}
