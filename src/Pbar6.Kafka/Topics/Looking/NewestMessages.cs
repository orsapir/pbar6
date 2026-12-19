using Confluent.Kafka;
using Pbar6.Kafka.Connecting;

namespace Pbar6.Kafka.Topics.Looking;

public sealed class NewestMessages(KafkaCluster cluster, string topic)
{
    private const int MostMessages = 400;
    private static readonly TimeSpan LongestRead = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan PollTime = TimeSpan.FromMilliseconds(200);

    private readonly SemaphoreSlim reading = new(1);
    private TopicSample? remembered;

    public async Task<TopicSample> Read(CancellationToken cancellation)
    {
        await reading.WaitAsync(cancellation);
        try
        {
            return remembered ??= await cluster.Look(consumer => ReadNow(consumer, cancellation), cancellation);
        }
        finally
        {
            reading.Release();
        }
    }

    private TopicSample ReadNow(IConsumer<byte[], byte[]> consumer, CancellationToken cancellation)
    {
        var partitions = KafkaCluster.FindPartitions(consumer, topic);
        if (partitions.Count == 0) return new TopicSample(0, []);
        var messagesPerPartition = Math.Max(1, MostMessages / partitions.Count);
        var ends = new Dictionary<int, long>();
        var starts = new List<TopicPartitionOffset>();
        foreach (var partition in partitions)
        {
            var offsets = KafkaCluster.ReadWatermarks(consumer, topic, partition);
            if (offsets.High.Value <= offsets.Low.Value) continue;
            ends[partition] = offsets.High.Value;
            starts.Add(new TopicPartitionOffset(topic, partition, Math.Max(offsets.Low.Value, offsets.High.Value - messagesPerPartition)));
        }
        return new TopicSample(partitions.Count, starts.Count == 0 ? [] : ReadUntil(consumer, starts, ends, cancellation));
    }

    private static List<LookedMessage> ReadUntil(IConsumer<byte[], byte[]> consumer, List<TopicPartitionOffset> starts, Dictionary<int, long> ends, CancellationToken cancellation)
    {
        var messages = new List<LookedMessage>();
        var lastUsefulMoment = DateTime.UtcNow + LongestRead;
        consumer.Assign(starts);
        while (ends.Count > 0 && DateTime.UtcNow < lastUsefulMoment)
        {
            cancellation.ThrowIfCancellationRequested();
            if (consumer.Consume(PollTime) is not { Message: { } message } found) continue;
            messages.Add(new LookedMessage(MessageText.TryRead(message.Key), found.Partition.Value, MessageText.TryParse(message.Value)));
            if (ends.TryGetValue(found.Partition.Value, out var end) && found.Offset.Value >= end - 1) ends.Remove(found.Partition.Value);
        }
        return messages;
    }
}
