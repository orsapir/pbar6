using Pbar6.Kafka.Topics;

namespace Pbar6.Kafka;

public static class KafkaConnections
{
    public static TopicReference Topic(string topic) => new(topic);
}
