using System.Collections.Concurrent;
using Confluent.Kafka;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Connecting;
using Pbar6.Kafka.Storing.Tables;

namespace Pbar6.Kafka.Storing.Capturing;

public sealed class PartitionPositions(KafkaCluster cluster, string topic, MessageLog log, RetryPolicy retry, ILogger logger)
{
    private readonly ConcurrentDictionary<int, long> nextByPartition = [];
    private readonly HashSet<int> ended = [];
    private bool wasAssigned;

    public bool AllReachedTheEnd => wasAssigned && nextByPartition.Keys.All(ended.Contains);

    public long? Find(int partition) => nextByPartition.TryGetValue(partition, out var next) ? next : null;

    public IReadOnlyList<TopicPartitionOffset> List() => nextByPartition.Select(position => new TopicPartitionOffset(topic, position.Key, position.Value)).ToList();

    public void MarkEnd(int partition) => ended.Add(partition);

    public void MoveTo(int partition, long next) => nextByPartition[partition] = next;

    public IReadOnlyList<TopicPartitionOffset> Open(IConsumer<byte[], byte[]> consumer, IReadOnlyList<int> partitions, CancellationToken cancellation)
    {
        foreach (var partition in partitions)
        {
            nextByPartition[partition] = FindStartWithRetries(consumer, partition, cancellation).GetAwaiter().GetResult();
            ended.Remove(partition);
        }
        wasAssigned = true;
        return partitions.Select(partition => new TopicPartitionOffset(topic, partition, nextByPartition[partition])).ToList();
    }

    public void Close(IEnumerable<TopicPartitionOffset> partitions)
    {
        foreach (var partition in partitions) nextByPartition.TryRemove(partition.Partition.Value, out _);
    }

    public async Task ReadAgain(IConsumer<byte[], byte[]> consumer, int partition, CancellationToken cancellation)
    {
        nextByPartition[partition] = await FindStartWithRetries(consumer, partition, cancellation);
        ended.Remove(partition);
        consumer.Seek(new TopicPartitionOffset(topic, partition, nextByPartition[partition]));
    }

    private Task<long> FindStartWithRetries(IConsumer<byte[], byte[]> consumer, int partition, CancellationToken cancellation) =>
        retry.Run(() => FindStart(consumer, partition, cancellation), cancellation);

    private async Task<long> FindStart(IConsumer<byte[], byte[]> consumer, int partition, CancellationToken cancellation)
    {
        var offsets = KafkaProblems.Translate(cluster.Name, () => KafkaCluster.ReadWatermarks(consumer, topic, partition));
        await log.StartPartition(partition, offsets.Low.Value, cancellation);
        var next = (await log.ReadPositions(cancellation))[partition];
        if (next > offsets.High.Value) throw new UserDecisionNeededException($"The table already has messages of {topic} up to offset {next - 1} in partition {partition}, but Kafka ends at {offsets.High.Value - 1}. The topic was probably deleted and created again. Use another table for it.");
        if (next >= offsets.Low.Value) return next;
        if (await log.RecordGap(partition, next, offsets.Low.Value, cancellation))
            logger.LogError("Messages are lost: partition {Partition} of {Topic}, offsets {From} to {To}. Kafka deleted them before they were copied", partition, topic, next, offsets.Low.Value - 1);
        return (await log.ReadPositions(cancellation))[partition];
    }
}
