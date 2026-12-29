using System.Diagnostics;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Safety;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Storing.Tables;
using Pbar6.Scripting.Configuration.Data.Topics;

namespace Pbar6.Kafka.Storing.Capturing;

public sealed class MessageCapture(KafkaCluster cluster, TopicSettings settings, MessageLog log, RetryPolicy retry, ILogger<MessageCapture> logger)
{
    private static readonly TimeSpan CleaningInterval = TimeSpan.FromHours(1);

    private readonly MessageReader reader = new(settings.Topic, settings.IdField);

    public async Task<long> Run(bool stopAtEnd, CancellationToken cancellation)
    {
        await retry.Run(() => log.EnsureReady(cancellation), cancellation);
        return await Task.Run(() => CopyUntilStopped(stopAtEnd, cancellation), CancellationToken.None);
    }

    public async Task<StoreStatus> ReadStatus(CancellationToken cancellation)
    {
        await log.EnsureReady(cancellation);
        var positions = await log.ReadPositions(cancellation);
        var waiting = await cluster.Look(consumer => KafkaCluster.FindPartitions(consumer, settings.Topic).Sum(partition =>
        {
            var offsets = KafkaCluster.ReadWatermarks(consumer, settings.Topic, partition);
            return Math.Max(0, offsets.High.Value - Math.Max(offsets.Low.Value, positions.GetValueOrDefault(partition)));
        }), cancellation);
        return new StoreStatus(await log.Count(cancellation), waiting, await log.ReadGaps(cancellation));
    }

    private async Task<long> CopyUntilStopped(bool stopAtEnd, CancellationToken cancellation)
    {
        var positions = new PartitionPositions(cluster, settings.Topic, log, retry, logger);
        using var consumer = cluster.PrepareConsumer($"pbar6-store-{settings.Topic}", config => config.EnablePartitionEof = true)
            .SetPartitionsAssignedHandler((source, partitions) => positions.Open(source, partitions.Select(partition => partition.Partition.Value).ToList(), cancellation))
            .SetPartitionsLostHandler((_, partitions) => positions.Close(partitions))
            .SetPartitionsRevokedHandler((_, partitions) => positions.Close(partitions))
            .Build();
        var collector = new MessageCollector(cluster.Name, consumer, positions, logger);
        consumer.Subscribe(settings.Topic);
        var copied = 0L;
        Stopwatch? sinceCleaning = null;
        try
        {
            while (!(stopAtEnd && positions.AllReachedTheEnd))
            {
                if (sinceCleaning is null || sinceCleaning.Elapsed > CleaningInterval)
                {
                    await DeleteOldMessages(cancellation);
                    sinceCleaning = Stopwatch.StartNew();
                }
                copied += await Save(consumer, positions, await collector.Collect(cancellation), cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            logger.LogInformation("Asked to stop. The next start goes on at the same message");
        }
        consumer.Close();
        return copied;
    }

    private async Task<long> Save(IConsumer<byte[], byte[]> consumer, PartitionPositions positions, IReadOnlyList<ConsumeResult<byte[], byte[]>> messages, CancellationToken cancellation)
    {
        var copied = 0L;
        foreach (var group in messages.GroupBy(message => message.Partition.Value))
        {
            if (positions.Find(group.Key) is not { } expected) continue;
            var fresh = group.Where(message => message.Offset.Value >= expected).Select(reader.Read).ToList();
            if (fresh.Count == 0) continue;
            if (await retry.Run(() => log.Append(group.Key, expected, fresh, cancellation), cancellation))
            {
                positions.MoveTo(group.Key, fresh[^1].Offset + 1);
                copied += fresh.Count;
            }
            else await positions.ReadAgain(consumer, group.Key, cancellation);
        }
        if (copied > 0) TellKafka(consumer, positions);
        return copied;
    }

    private void TellKafka(IConsumer<byte[], byte[]> consumer, PartitionPositions positions)
    {
        try { consumer.Commit(positions.List()); }
        catch (KafkaException problem) { logger.LogDebug("Kafka did not save the position. The table has it: {Problem}", problem.Error.Reason); }
    }

    private async Task DeleteOldMessages(CancellationToken cancellation)
    {
        if (settings.Store!.KeepDays is not { } days) return;
        var deleted = await retry.Run(() => log.DeleteOlderThan(TimeSpan.FromDays(days), cancellation), cancellation);
        if (deleted > 0) logger.LogInformation("{Deleted:N0} messages older than {Days} days were deleted from the table, as keepDays in the settings says", deleted, days);
    }
}
