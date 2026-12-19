using Confluent.Kafka;
using Pbar6.Core.Execution.Load;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Connecting;
using Pbar6.Scripting.Configuration.Data.Topics;

namespace Pbar6.Kafka.Watching;

public sealed class ConsumerLagSignal(KafkaCluster cluster, string topic, string group, ConsumerSettings limits) : ILoadSignal
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(15);

    public string Name => $"consumer {group} of {topic}";

    public async Task<LoadLevel> Read(CancellationToken cancellation) => await CountUnread(cancellation) switch
    {
        var unread when unread > limits.StopAbove => LoadLevel.Critical,
        var unread when unread > limits.SlowDownAbove => LoadLevel.High,
        _ => LoadLevel.Calm,
    };

    public Task<long> CountUnread(CancellationToken cancellation) => cluster.Look(CountUnread, cancellation, group);

    private long CountUnread(IConsumer<byte[], byte[]> consumer)
    {
        var partitions = KafkaCluster.FindPartitions(consumer, topic).Select(partition => new TopicPartition(topic, partition)).ToList();
        var read = consumer.Committed(partitions, LongestWait);
        if (read.All(position => position.Offset == Offset.Unset)) throw new UserDecisionNeededException($"{group} has never read {topic}, so its name is probably wrong");
        return read.Sum(position => CountUnread(position, KafkaCluster.ReadWatermarks(consumer, topic, position.Partition.Value)));
    }

    private static long CountUnread(TopicPartitionOffset read, WatermarkOffsets offsets) => Math.Max(0, offsets.High.Value - (read.Offset == Offset.Unset ? offsets.Low.Value : read.Offset.Value));
}
