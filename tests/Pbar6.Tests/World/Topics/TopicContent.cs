using Confluent.Kafka;

namespace Pbar6.Tests.World.Topics;

public static class TopicContent
{
    private const int Partitions = 4;
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    public static Task<IReadOnlyList<ReceivedMessage>> ReadAll(string address, string topic) => Task.Run<IReadOnlyList<ReceivedMessage>>(() =>
    {
        using var consumer = new ConsumerBuilder<string, string?>(new ConsumerConfig { BootstrapServers = address, GroupId = "test-reads-all", EnableAutoCommit = false }).SetValueDeserializer(new TextOrNothing()).Build();
        var messages = new List<ReceivedMessage>();
        foreach (var partition in Enumerable.Range(0, Partitions).Select(number => new TopicPartition(topic, number)))
        {
            var offsets = consumer.QueryWatermarkOffsets(partition, LongestWait);
            if (offsets.High == offsets.Low) continue;
            consumer.Assign(new TopicPartitionOffset(partition, offsets.Low));
            while (true)
            {
                var found = consumer.Consume(LongestWait) ?? throw new InvalidOperationException($"{topic} stopped answering");
                messages.Add(new ReceivedMessage(partition.Partition.Value, found.Offset.Value, found.Message.Key, found.Message.Value));
                if (found.Offset.Value >= offsets.High.Value - 1) break;
            }
        }
        return messages;
    });

    public static IReadOnlyDictionary<string, ReceivedMessage> NewestOfEachKey(this IEnumerable<ReceivedMessage> messages) =>
        messages.GroupBy(message => message.Key).ToDictionary(group => group.Key, group => group.MaxBy(message => message.Offset)!);

    private sealed class TextOrNothing : IDeserializer<string?>
    {
        public string? Deserialize(ReadOnlySpan<byte> data, bool isNull, SerializationContext context) => isNull ? null : System.Text.Encoding.UTF8.GetString(data);
    }
}
